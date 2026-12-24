using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Matin;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Planning;
using AounAuto.Infrastructure.Relances;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record CompteursMatinDto(int VoituresDuJour, int RdvAValider, int MessagesATraiter, int AEncaisser, decimal MontantAEncaisser);

public sealed record DecisionMatinDto(SorteDecision Sorte, string Texte, string Action, string Lien, Guid? RdvId);

/// <summary>
/// Une ligne de « Voitures du jour » : une voiture déjà à l'atelier (<paramref name="PassageId"/>) ou un rendez-vous validé
/// pour aujourd'hui dont la voiture n'est pas encore arrivée (étape « Attendue »).
/// </summary>
public sealed record VoitureDuJourDto(
    string Heure, DateTimeOffset Le, string? Voiture, string? Plaque, string? Client, string Prestation, TypePoste Poste,
    string Etape, bool EnRetard, Guid? PassageId, Guid? RdvId);

public sealed record DemandeMatinDto(Guid Id, string Qui, string Prestation, string Quand, OrigineRdv Origine);

public sealed record MatinDto(
    string Date, string Horaires, bool Ferme, CompteursMatinDto Compteurs, List<DecisionMatinDto> Decisions,
    List<VoitureDuJourDto> Voitures, List<DemandeMatinDto> Demandes);

/// <summary>
/// Page du matin du gérant : la journée en un écran (voitures du jour, demandes de rendez-vous, messages, à encaisser)
/// et les 2 décisions qui ne peuvent pas attendre. Lecture seule : les décisions se prennent avec les routes existantes.
/// </summary>
public static class MatinEndpoints
{
    /// <summary>Une demande de rendez-vous qui attend depuis plus longtemps devient une décision du jour.</summary>
    private static readonly TimeSpan AttenteRdv = TimeSpan.FromMinutes(30);

    public static IEndpointRouteBuilder MapMatin(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/gerant/matin", LireAsync).RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Matin)).WithTags("Page du matin");
        return app;
    }

    private static async Task<MatinDto> LireAsync(AounAutoDbContext db, ServicePlanningAtelier planning, ServiceRelances relances,
        ServicePapiers papiers,
        TimeProvider horloge, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var jour = HeureTunisie.Jour(maintenant);
        var debutJour = HeureTunisie.DebutJourUtc(jour);
        var finJour = HeureTunisie.DebutJourUtc(jour.AddDays(1));
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);

        // Voitures au garage : pas encore payées, ou payées aujourd'hui (comme l'écran Atelier).
        var passages = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule)
            .Where(p => p.Etape != EtapePassage.Payee || p.PayeeLe >= debutJour)
            .ToListAsync(ct);

        var rdvs = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service)
            .Where(r => r.Statut == StatutRdv.EnAttente
                        || (r.Statut == StatutRdv.Valide && r.Debut >= debutJour && r.Debut < finJour)
                        || (r.Statut == StatutRdv.ARappeler && r.TraiteLe >= debutJour.AddDays(-1)))
            .ToListAsync(ct);
        var vehiculeIds = rdvs.Where(r => r.VehiculeId != null).Select(r => r.VehiculeId!.Value).ToList();
        var vehicules = await db.Vehicules.AsNoTracking().Where(v => vehiculeIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);

        var conversations = await db.Conversations.AsNoTracking().Include(c => c.Client)
            .Where(c => c.Statut == StatutConversation.ATraiter)
            .OrderBy(c => c.DernierMessageLe)
            .ToListAsync(ct);

        // ---- Voitures du jour ----
        var voitures = passages.Select(p => new VoitureDuJourDto(
                Heure(p.RecueLe), p.RecueLe, p.Vehicule.Modele, p.Vehicule.Immatriculation, NomClient(p.Client), p.Travaux, p.Poste,
                Etape(p.Etape), EnRetard(p, maintenant), p.Id, null))
            .ToList();
        // Un rendez-vous du jour dont la voiture est déjà reçue aujourd'hui (même véhicule, ou même client) n'est pas compté deux fois.
        var arrivees = passages.Where(p => p.RecueLe >= debutJour).ToList();
        foreach (var r in rdvs.Where(r => r.Statut == StatutRdv.Valide).OrderBy(r => r.Debut))
        {
            var arrivee = arrivees.FirstOrDefault(p => r.VehiculeId is { } v ? p.VehiculeId == v : p.ClientId == r.ClientId);
            if (arrivee is not null)
            {
                arrivees.Remove(arrivee);
                continue;
            }
            var vehicule = r.VehiculeId is { } id && vehicules.TryGetValue(id, out var v) ? v : null;
            voitures.Add(new VoitureDuJourDto(
                Heure(r.Debut), r.Debut, vehicule?.Modele ?? r.VehiculeDescription, vehicule?.Immatriculation, NomClient(r.Client),
                r.Service.Nom, Postes.Pour(r.Service.Categorie), "Attendue", false, null, r.Id));
        }
        voitures = voitures.OrderBy(v => v.Le).ToList();

        // ---- Demandes de rendez-vous ----
        var enAttente = rdvs.Where(r => r.Statut == StatutRdv.EnAttente).OrderBy(r => r.Debut).ToList();
        var demandes = enAttente
            .Select(r => new DemandeMatinDto(r.Id, Qui(r, vehicules), r.Service.Nom, ServiceRendezVous.Format(r.Debut), r.Origine))
            .ToList();

        var aEncaisser = passages.Where(p => p.Etape == EtapePassage.Prete).ToList();

        // ---- Décisions du jour ----
        var candidates = new List<DecisionDuJour>();
        foreach (var r in enAttente.Where(r => r.Debut > maintenant))
        {
            var aujourdhui = r.Debut < finJour;
            if (!aujourdhui && maintenant - r.CreeLe < AttenteRdv)
                continue; // demande toute fraîche pour un autre jour : la liste des demandes suffit
            candidates.Add(new DecisionDuJour(
                aujourdhui ? SorteDecision.RdvAujourdhui : SorteDecision.RdvAValider,
                $"{Qui(r, vehicules)} attend votre réponse : {r.Service.Nom}, {ServiceRendezVous.Format(r.Debut)}.",
                "Valider", "/rendez-vous", r.Id, r.CreeLe));
        }
        foreach (var b in await db.Signalements.AsNoTracking().Where(s => s.ReponduLe == null)
                     .Join(db.Passages, s => s.PassageId, p => p.Id, (s, p) => new { s.Texte, s.Par, s.Le, p.Vehicule.Immatriculation }).ToListAsync(ct))
            candidates.Add(new DecisionDuJour(SorteDecision.PosteBloque, $"{b.Par ?? "Le poste"} est bloqué sur {b.Immatriculation} : {b.Texte}",
                "Répondre", "/atelier", Depuis: b.Le));
        foreach (var p in passages.Where(p => EnRetard(p, maintenant)))
            candidates.Add(new DecisionDuJour(SorteDecision.VoitureEnRetard,
                $"{Voiture(p)} devait être prête à {Heure(p.FinPrevueLe)} : changez sa durée ou passez-la à « prête ».",
                "Ouvrir l'atelier", "/atelier", Depuis: p.FinPrevueLe));
        foreach (var t in (await planning.LireAsync(jour, ct)).Travaux.Where(t => t.Alerte is not null))
            candidates.Add(new DecisionDuJour(SorteDecision.SansPersonne, $"{t.Voiture ?? t.Plaque ?? t.Client ?? "Une voiture"}, {t.Prestation} à {Heure(t.Debut)} : {t.Alerte}.",
                "Ouvrir le planning", "/planning", Depuis: t.Debut));
        if (conversations.Count > 0)
            candidates.Add(new DecisionDuJour(SorteDecision.MessagesATraiter,
                conversations.Count == 1
                    ? $"{NomClient(conversations[0].Client)} attend votre réponse sur WhatsApp" + (conversations[0].RaisonATraiter is { Length: > 0 } raison ? $" ({raison})." : ".")
                    : $"{conversations.Count} clients attendent votre réponse sur WhatsApp.",
                "Répondre", conversations.Count == 1 ? $"/messages/{conversations[0].Id}" : "/messages", Depuis: conversations[0].DernierMessageLe));
        foreach (var r in rdvs.Where(r => r.Statut == StatutRdv.ARappeler))
            candidates.Add(new DecisionDuJour(SorteDecision.ClientARappeler,
                $"Rappelez {Qui(r, vehicules)} pour fixer un autre créneau ({r.Service.Nom}).",
                "Appeler", $"tel:{r.Client.Telephone}", Depuis: r.TraiteLe));
        if (aEncaisser.Count > 0)
            candidates.Add(new DecisionDuJour(SorteDecision.AEncaisser,
                (aEncaisser.Count == 1 ? $"{Voiture(aEncaisser[0])} est prête et pas encore payée"
                    : $"{aEncaisser.Count} voitures sont prêtes et pas encore payées")
                + (aEncaisser.Sum(p => p.MontantTtc ?? 0) is > 0m and var total ? $" ({PageDuMatin.Montant(total)})." : "."),
                "Voir la caisse", "/caisse", Depuis: aEncaisser.Min(p => p.PreteLe)));

        // Avec l'envoi automatique, il ne reste à voir que les clients à appeler : pas une décision du jour.
        if (!reglages.RelancesAutomatiques && (await relances.ARappelerAsync(ct)).Count(e => e.Echeance is not null) is var dus and > 0)
            candidates.Add(new DecisionDuJour(SorteDecision.EntretiensARappeler,
                dus == 1 ? "Un client a un entretien qui arrive à échéance." : $"{dus} clients ont un entretien qui arrive à échéance.", "Voir les rappels", "/relances"));

        if ((await papiers.DusAsync(ct)).Count(d => d.Echec is not null || !reglages.PapiersAutomatiques) is var aPrevenir and > 0)
            candidates.Add(new DecisionDuJour(SorteDecision.EntretiensARappeler,
                (aPrevenir == 1 ? "Un client est à prévenir" : $"{aPrevenir} clients sont à prévenir") + " : contrôle technique ou assurance bientôt à refaire.",
                "Voir les rappels", "/relances"));

        var decisions = PageDuMatin.Choisir(candidates)
            .Select(d => new DecisionMatinDto(d.Sorte, d.Texte, d.Action, d.Lien, d.RdvId))
            .ToList();

        return new MatinDto(
            PageDuMatin.Date(jour),
            PageDuMatin.Horaires(reglages, jour),
            reglages.JoursFermeture.Contains(jour.DayOfWeek),
            new CompteursMatinDto(voitures.Count, enAttente.Count, conversations.Count, aEncaisser.Count, aEncaisser.Sum(p => p.MontantTtc ?? 0)),
            decisions, voitures, demandes);
    }

    private static bool EnRetard(Passage p, DateTimeOffset maintenant) =>
        p.Etape is EtapePassage.Recue or EtapePassage.EnCours && p.FinPrevueLe < maintenant;

    private static string Etape(EtapePassage etape) => etape switch
    {
        EtapePassage.Recue => "Reçue",
        EtapePassage.EnCours => "Sur le poste",
        EtapePassage.Prete => "Prête",
        _ => "Payée",
    };

    private static string Heure(DateTimeOffset instant) => HeureTunisie.De(instant).ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string NomClient(Client client) => string.IsNullOrWhiteSpace(client.Nom) ? client.Telephone : client.Nom;

    /// <summary>« Golf 8 · 214 TU 5521 » ou « Voiture 214 TU 5521 ».</summary>
    private static string Voiture(Passage p) =>
        string.IsNullOrWhiteSpace(p.Vehicule.Modele) ? $"Voiture {p.Vehicule.Immatriculation}" : $"{p.Vehicule.Modele} · {p.Vehicule.Immatriculation}";

    /// <summary>« Mehdi · Peugeot 208 ».</summary>
    private static string Qui(DemandeRdv r, IReadOnlyDictionary<Guid, Vehicule> vehicules)
    {
        var voiture = r.VehiculeId is { } id && vehicules.TryGetValue(id, out var v) ? v.Modele ?? v.Immatriculation : r.VehiculeDescription;
        return string.IsNullOrWhiteSpace(voiture) ? NomClient(r.Client) : $"{NomClient(r.Client)} · {voiture}";
    }
}
