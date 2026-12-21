using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Caisse;

public sealed record SaisieDemande(DateOnly Jour, TypeCorrection Type, Guid? DepenseId, Guid? PassageId, string? Libelle, decimal? Montant,
    ColonneDepense? Colonne, decimal? MontantTtc, TypePoste? Poste, string? Motif);

public enum ResultatDecision
{
    Appliquee,
    Introuvable,
    DejaTraitee,
    CibleDisparue,
}

/// <summary>Demandes de correction du comptoir sur un jour passé ou fermé, décidées par l'admin.</summary>
public sealed class ServiceCorrections(AounAutoDbContext db, IEnvoiWhatsApp envoi, IConfiguration configuration, TimeProvider horloge,
    ILogger<ServiceCorrections> journal, Offres.ServiceOffres offres)
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « {{1}} demande une correction de la caisse du {{2}} : {{3}}. Ouvrez l'appli pour valider. »</summary>
    public const string ModeleDemande = "demande_correction_caisse";

    public const string MessageDepenseAchat = "Cette dépense vient d'un achat : c'est l'achat qui se corrige (page Achats).";

    /// <exception cref="ArgumentException">Demande incomplète ou cible inexistante.</exception>
    public async Task<DemandeCorrection> CreerAsync(SaisieDemande s, Guid par, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        if (s.Jour > HeureTunisie.Jour(maintenant))
            throw new ArgumentException("Ce jour n'est pas encore arrivé.");
        var demande = DemandeCorrection.Creer(s.Jour, s.Type, s.DepenseId, s.PassageId, s.Libelle, s.Montant, s.Colonne, s.MontantTtc,
            s.Poste, s.Motif, par, maintenant);
        if (demande.DepenseId is { } depenseId && !await db.Depenses.AnyAsync(d => d.Id == depenseId, ct))
            throw new ArgumentException("Cette dépense n'existe pas.");
        if (demande.DepenseId is { } idAchat && await db.Depenses.AnyAsync(d => d.Id == idAchat && d.AchatId != null, ct))
            throw new ArgumentException(MessageDepenseAchat);
        if (demande.PassageId is { } passageId && !await db.Passages.AnyAsync(p => p.Id == passageId && p.Etape == EtapePassage.Payee, ct))
            throw new ArgumentException("Seule une voiture payée peut être corrigée ainsi.");

        db.DemandesCorrection.Add(demande);
        await db.SaveChangesAsync(ct);
        await AlerterAdminAsync(demande, par, ct);
        return demande;
    }

    public async Task<ResultatDecision> AccepterAsync(Guid id, Guid admin, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var resultat = await DeciderAsync(id, StatutDemande.Acceptee, admin, ct);
        if (resultat != ResultatDecision.Appliquee)
            return resultat;

        var demande = await db.DemandesCorrection.AsNoTracking().SingleAsync(d => d.Id == id, ct);
        if (!await AppliquerAsync(demande, ct))
        {
            await transaction.RollbackAsync(ct); // la demande reste en attente : l'admin la refusera
            return ResultatDecision.CibleDisparue;
        }
        await transaction.CommitAsync(ct);
        return ResultatDecision.Appliquee;
    }

    public Task<ResultatDecision> RefuserAsync(Guid id, Guid admin, CancellationToken ct) => DeciderAsync(id, StatutDemande.Refusee, admin, ct);

    /// <summary>Passe la demande de « en attente » à la décision en une requête : un double clic ne l'applique qu'une fois.</summary>
    private async Task<ResultatDecision> DeciderAsync(Guid id, StatutDemande statut, Guid admin, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var traitees = await db.DemandesCorrection
            .Where(d => d.Id == id && d.Statut == StatutDemande.EnAttente)
            .ExecuteUpdateAsync(d => d
                .SetProperty(x => x.Statut, statut)
                .SetProperty(x => x.TraiteePar, admin)
                .SetProperty(x => x.TraiteeLe, maintenant), ct);
        if (traitees == 1)
            return ResultatDecision.Appliquee;
        return await db.DemandesCorrection.AnyAsync(d => d.Id == id, ct) ? ResultatDecision.DejaTraitee : ResultatDecision.Introuvable;
    }

    private async Task<bool> AppliquerAsync(DemandeCorrection d, CancellationToken ct)
    {
        switch (d.Type)
        {
            case TypeCorrection.AjoutDepense:
                db.Depenses.Add(Depense.Creer(d.Jour, d.Libelle, d.Montant!.Value, d.Colonne!.Value, d.DemandeePar, horloge.GetUtcNow()));
                await db.SaveChangesAsync(ct);
                return true;
            case TypeCorrection.ModificationDepense:
                var depense = await db.Depenses.SingleOrDefaultAsync(x => x.Id == d.DepenseId, ct);
                if (depense is null)
                    return false;
                depense.Modifier(d.Libelle, d.Montant!.Value, d.Colonne!.Value);
                await db.SaveChangesAsync(ct);
                return true;
            case TypeCorrection.SuppressionDepense:
                return await db.Depenses.Where(x => x.Id == d.DepenseId).ExecuteDeleteAsync(ct) == 1;
            case TypeCorrection.CorrectionPassage:
                if (await db.Passages.Where(p => p.Id == d.PassageId && p.Etape == EtapePassage.Payee)
                        .ExecuteUpdateAsync(p => p
                            .SetProperty(x => x.MontantTtc, d.MontantTtc)
                            .SetProperty(x => x.Poste, d.Poste!.Value), ct) != 1)
                    return false;
                // Poste ou montant changé : les bons gagnés par ce paiement sont recalculés.
                await offres.ReevaluerAsync(d.PassageId!.Value, ct);
                return true;
            default:
                return false;
        }
    }

    private async Task AlerterAdminAsync(DemandeCorrection d, Guid par, CancellationToken ct)
    {
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : demande de correction {Id} visible seulement dans l'appli", d.Id);
            return;
        }
        var nom = await db.Users.AsNoTracking().Where(u => u.Id == par).Select(u => u.NomAffiche).SingleOrDefaultAsync(ct) ?? "Le comptoir";
        try
        {
            await envoi.EnvoyerModeleAsync(admin, ModeleDemande, "fr",
                [nom, d.Jour.ToString("dd/MM", CultureInfo.InvariantCulture), Resume(d)], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte de correction {Id} non envoyée à l'admin ; la demande reste visible dans l'appli", d.Id);
        }
    }

    /// <summary>Ce que la demande change, en une ligne.</summary>
    public static string Resume(DemandeCorrection d) => d.Type switch
    {
        TypeCorrection.AjoutDepense => $"ajouter la dépense « {d.Libelle} » de {Dt(d.Montant)}",
        TypeCorrection.ModificationDepense => $"changer une dépense en « {d.Libelle} », {Dt(d.Montant)}",
        TypeCorrection.SuppressionDepense => "supprimer une dépense",
        TypeCorrection.CorrectionPassage => $"corriger une voiture payée : {Dt(d.MontantTtc)}",
        _ => d.Type.ToString(),
    };

    public static string Dt(decimal? montant) =>
        (montant ?? 0m).ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',') + " DT";
}
