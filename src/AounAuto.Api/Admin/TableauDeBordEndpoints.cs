using AounAuto.Api.Caisse;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Admin;

/// <summary>Chiffres de la période d'avant, pour comparer.</summary>
public sealed record ComparaisonDto(DateOnly Du, DateOnly Au, decimal TotalRecettes, decimal Benefice, int NombreVoitures,
    decimal? EvolutionRecettes, decimal? EvolutionBenefice);

/// <param name="JoursNonFermes">Jours passés de la période avec de l'activité mais sans fermeture de caisse.</param>
/// <param name="Corrections">Les 5 plus anciennes demandes de correction en attente.</param>
public sealed record AValiderDto(int CorrectionsEnAttente, List<DemandeDto> Corrections, int RendezVousEnAttente, int ConversationsATraiter,
    int VoituresAEncaisser, decimal MontantAEncaisser, List<DateOnly> JoursNonFermes, int AchatsAValider = 0, int RemboursementsAValider = 0,
    decimal MontantRemboursementsAValider = 0, int FacturesAPayer = 0,
    int MachinesEnPanne = 0, int EntretiensEnRetard = 0, int MesuresHorsLimite = 0);

public sealed record TableauDeBordDto(Periode Periode, DateOnly Du, DateOnly Au, Bilan Bilan, ComparaisonDto Precedente,
    int NouveauxClients, AValiderDto AValider);

/// <summary>Tableau de bord de l'admin : le garage en chiffres sur un jour, une semaine ou un mois, et ce qui attend sa décision.</summary>
public static class TableauDeBordEndpoints
{
    public static IEndpointRouteBuilder MapTableauDeBord(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/tableau-de-bord", async (string? periode, DateOnly? jour, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var p = Periode.Mois;
            if (periode is not null && (!Enum.TryParse(periode, ignoreCase: true, out p) || !Enum.IsDefined(p)))
                return Results.BadRequest(new { erreur = "Période inconnue : Jour, Semaine ou Mois." });
            var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
            var reference = jour ?? aujourdhui;
            if (reference > aujourdhui)
                return Results.BadRequest(new { erreur = "Ce jour n'est pas encore arrivé." });

            var courante = Periodes.Courante(p, reference, aujourdhui);
            var precedente = Periodes.Precedente(p, courante);
            var bilan = await BilanAsync(db, courante, ct);
            var avant = await BilanAsync(db, precedente, ct);

            var garage = await db.ModulesGarageAsync(ct);
            var aValider = SansModulesEteints(await AValiderAsync(db, courante, aujourdhui, bilan.JoursActifs, ct), garage);
            if (garage.Actif(Modules.Machines))
            {
                var (pannes, retards, horsLimite) = await Machines.MachinesEndpoints.ASuivreAsync(db, aujourdhui, ct);
                aValider = aValider with { MachinesEnPanne = pannes.Count, EntretiensEnRetard = retards, MesuresHorsLimite = horsLimite };
            }
            var (debut, fin) = Bornes(courante);
            var nouveaux = await db.Clients.AsNoTracking().CountAsync(c => c.CreeLe >= debut && c.CreeLe < fin, ct);

            return Results.Ok(new TableauDeBordDto(p, courante.Du, courante.Au, PourGarage(bilan.Bilan, garage),
                new ComparaisonDto(precedente.Du, precedente.Au, avant.Bilan.TotalRecettes, avant.Bilan.Benefice, avant.Bilan.NombreVoitures,
                    CalculBilan.Evolution(bilan.Bilan.TotalRecettes, avant.Bilan.TotalRecettes),
                    CalculBilan.Evolution(bilan.Bilan.Benefice, avant.Bilan.Benefice)),
                nouveaux,
                aValider));
        }).RequireAuthorization("Admin").WithTags("Admin");

        return app;
    }

    /// <summary>Un service que le garage ne propose pas disparaît du bilan, sauf s'il porte encore de l'argent sur la période.</summary>
    private static Bilan PourGarage(Bilan bilan, EtatModules garage) => bilan with
    {
        Services = [.. bilan.Services
            .Where(s => garage.Postes.Contains(s.Poste) || s.Recettes != 0 || s.Depenses != 0 || s.NombreVoitures > 0)
            .Select(s => s with { Nom = garage.NomPoste(s.Poste) })],
    };

    private static AValiderDto SansModulesEteints(AValiderDto a, EtatModules garage)
    {
        if (!garage.Actif(Modules.Caisse))
            a = a with { CorrectionsEnAttente = 0, Corrections = [], JoursNonFermes = [] };
        if (!garage.Actif(Modules.RendezVous))
            a = a with { RendezVousEnAttente = 0 };
        if (!garage.Actif(Modules.Messages))
            a = a with { ConversationsATraiter = 0 };
        if (!garage.Actif(ModulesGarage.AchatsStock))
            a = a with { AchatsAValider = 0, RemboursementsAValider = 0, MontantRemboursementsAValider = 0, FacturesAPayer = 0 };
        return a;
    }

    private static (DateTimeOffset Debut, DateTimeOffset Fin) Bornes(Intervalle i) =>
        (HeureTunisie.DebutJourUtc(i.Du), HeureTunisie.DebutJourUtc(i.Au.AddDays(1)));

    /// <summary>Recettes (voitures payées dans la période, heure de Tunis) et dépenses de la période.</summary>
    private static async Task<(Bilan Bilan, HashSet<DateOnly> JoursActifs)> BilanAsync(AounAutoDbContext db, Intervalle i, CancellationToken ct)
    {
        var (debut, fin) = Bornes(i);
        var recettes = await db.Passages.AsNoTracking()
            .Where(x => x.Etape == EtapePassage.Payee && x.PayeeLe >= debut && x.PayeeLe < fin)
            .Select(x => new { x.Poste, Montant = x.MontantTtc ?? 0m, x.MontantAvantRemise, PayeeLe = x.PayeeLe!.Value })
            .ToListAsync(ct);
        var depenses = await db.Depenses.AsNoTracking().Where(d => d.Jour >= i.Du && d.Jour <= i.Au)
            .Select(d => new { d.Colonne, d.Montant, d.Jour }).ToListAsync(ct);

        var jours = recettes.Select(r => HeureTunisie.Jour(r.PayeeLe)).Concat(depenses.Select(d => d.Jour)).ToHashSet();
        return (CalculBilan.Calculer(recettes.Select(r => (r.Poste, r.Montant, r.MontantAvantRemise)),
            depenses.Select(d => (d.Colonne, d.Montant))), jours);
    }

    private static async Task<AValiderDto> AValiderAsync(AounAutoDbContext db, Intervalle i, DateOnly aujourdhui, HashSet<DateOnly> joursActifs,
        CancellationToken ct)
    {
        var enAttente = db.DemandesCorrection.AsNoTracking().Where(d => d.Statut == StatutDemande.EnAttente);
        var corrections = await CorrectionsEndpoints.VersDtoAsync(db, await enAttente.OrderBy(d => d.DemandeeLe).Take(5).ToListAsync(ct), ct);
        var aEncaisser = await db.Passages.AsNoTracking().Where(x => x.Etape == EtapePassage.Prete)
            .Select(x => x.MontantTtc ?? 0m).ToListAsync(ct);
        var fermes = (await db.CloturesCaisse.AsNoTracking().Where(c => c.Jour >= i.Du && c.Jour <= i.Au)
            .Select(c => c.Jour).ToListAsync(ct)).ToHashSet();

        return new AValiderDto(
            await enAttente.CountAsync(ct),
            corrections,
            await db.RendezVous.AsNoTracking().CountAsync(r => r.Statut == StatutRdv.EnAttente, ct),
            await db.Conversations.AsNoTracking().CountAsync(c => c.Statut == StatutConversation.ATraiter, ct),
            aEncaisser.Count,
            aEncaisser.Sum(),
            // Aujourd'hui n'est pas en retard : la caisse se ferme le soir.
            joursActifs.Where(j => j < aujourdhui && !fermes.Contains(j)).Order().ToList(),
            await db.Achats.AsNoTracking().CountAsync(a => a.Statut == Domain.Achats.StatutAchat.AValider, ct),
            await db.DemandesRemboursement.AsNoTracking().CountAsync(d => d.Statut == Domain.Achats.StatutRemboursement.Soumise, ct),
            await db.DemandesRemboursement.AsNoTracking().Where(d => d.Statut == Domain.Achats.StatutRemboursement.Soumise)
                .SumAsync(d => (decimal?)d.MontantDemande, ct) ?? 0,
            await db.Achats.AsNoTracking().CountAsync(a => a.PayePar == Domain.Achats.PayePar.Garage && !a.Paye
                && a.Statut != Domain.Achats.StatutAchat.Annule, ct));
    }
}
