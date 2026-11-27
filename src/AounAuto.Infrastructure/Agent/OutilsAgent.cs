using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Les outils de l'agent : ils lisent la base, l'agent n'a pas d'autre source.</summary>
public sealed class OutilsAgent(AounAutoDbContext db)
{
    public const string Catalogue = "catalogue";
    public const string InfosGarage = "infos_garage";
    public const string PasserLaMain = "passer_la_main";
    public const string MaVoiture = "ma_voiture";

    public static readonly IReadOnlyList<OutilDefinition> Definitions =
    [
        new(Catalogue,
            "Liste à jour des services du garage (lavage, detailing, mécanique rapide) avec prix TTC en dinars et durée, et des options. "
            + "À appeler avant de donner un prix ou de dire si un service existe.",
            Schema(new { type = "object", properties = new { } })),
        new(InfosGarage,
            "Nom, adresse, lien Google Maps, téléphone, horaires d'ouverture et jours de fermeture du garage.",
            Schema(new { type = "object", properties = new { } })),
        new(MaVoiture,
            "Les voitures de ce client actuellement au garage (non payées) : immatriculation, travaux, étape "
            + "(reçue, en cours, prête) et montant à payer. À appeler quand le client demande où en est sa voiture ou combien il doit.",
            Schema(new { type = "object", properties = new { } })),
        new(PasserLaMain,
            "Transmet la conversation au gérant. À utiliser pour tout ce que les autres outils ne couvrent pas : "
            + "prise de rendez-vous, réclamation, négociation de prix, demande particulière.",
            Schema(new
            {
                type = "object",
                properties = new { raison = new { type = "string", description = "Résumé court de la demande du client." } },
                required = new[] { "raison" },
            })),
    ];

    public async Task<string> ExecuterAsync(string nom, JsonElement entree, Conversation conversation, CancellationToken ct) => nom switch
    {
        Catalogue => await CatalogueAsync(ct),
        InfosGarage => await InfosGarageAsync(ct),
        PasserLaMain => PasserLaMainVers(conversation, entree),
        MaVoiture => await MaVoitureAsync(conversation.ClientId, ct),
        _ => $"Outil inconnu : {nom}.",
    };

    /// <summary>Uniquement les voitures du client de la conversation : jamais celles d'un autre.</summary>
    private async Task<string> MaVoitureAsync(Guid clientId, CancellationToken ct)
    {
        var passages = await db.Passages.AsNoTracking().Include(p => p.Vehicule)
            .Where(p => p.ClientId == clientId && p.Etape != EtapePassage.Payee)
            .OrderBy(p => p.RecueLe)
            .ToListAsync(ct);
        if (passages.Count == 0)
            return JsonSerializer.Serialize(new
            {
                voitures = Array.Empty<object>(),
                consigne = "Aucune voiture n'est enregistrée au garage pour ce numéro : dis-le et propose de transmettre au gérant.",
            }, Json);

        return JsonSerializer.Serialize(new
        {
            voitures = passages.Select(p => new
            {
                immatriculation = p.Vehicule.Immatriculation,
                modele = p.Vehicule.Modele,
                travaux = p.Travaux,
                etape = EtapesFrancais.Nom(p.Etape),
                montantTtc = p.MontantTtc is { } m ? $"{m.ToString("0.000", CultureInfo.InvariantCulture)} DT" : "pas encore fixé",
            }),
        }, Json);
    }

    /// <summary>Montants que l'agent a le droit d'annoncer à ce client : catalogue + ses propres voitures au garage.</summary>
    public async Task<HashSet<decimal>> MontantsConnusAsync(Guid clientId, CancellationToken ct)
    {
        var montants = new HashSet<decimal>();
        montants.UnionWith(await db.Services.AsNoTracking().Where(s => s.Actif && s.PrixTtc != null).Select(s => s.PrixTtc!.Value).ToListAsync(ct));
        montants.UnionWith(await db.Options.AsNoTracking().Where(o => o.Actif && o.PrixFixe != null).Select(o => o.PrixFixe!.Value).ToListAsync(ct));
        montants.UnionWith(await db.Passages.AsNoTracking()
            .Where(p => p.ClientId == clientId && p.Etape != EtapePassage.Payee && p.MontantTtc != null)
            .Select(p => p.MontantTtc!.Value).ToListAsync(ct));
        return montants;
    }

    private async Task<string> CatalogueAsync(CancellationToken ct)
    {
        var services = (await db.Services.AsNoTracking().Where(s => s.Actif).ToListAsync(ct))
            .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre)
            .Select(s => new
            {
                categorie = s.Categorie.ToString(),
                nom = s.Nom,
                prixTtcDinars = Prix(s.PrixTtc),
                dureeMinutes = s.DureeMinutes,
            });
        var options = (await db.Options.AsNoTracking().Where(o => o.Actif).OrderBy(o => o.Ordre).ToListAsync(ct))
            .Select(o => new
            {
                nom = o.Nom,
                prixTtcDinars = o.PourcentageSupplement is { } p ? $"+{p.ToString("0.##", CultureInfo.InvariantCulture)} % du service" : Prix(o.PrixFixe),
            });
        return JsonSerializer.Serialize(new { services, options }, Json);
    }

    private async Task<string> InfosGarageAsync(CancellationToken ct)
    {
        var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var infos = new Dictionary<string, object>
        {
            ["nom"] = r.Nom,
            ["horaires"] = $"{r.Ouverture.ToString("HH:mm", CultureInfo.InvariantCulture)} à {r.Fermeture.ToString("HH:mm", CultureInfo.InvariantCulture)}",
            ["joursFermeture"] = r.JoursFermeture.Select(JoursFrancais.Nom).ToArray(),
        };
        // Seules les valeurs réellement renseignées par le gérant sont données au modèle,
        // pour qu'il ne recopie jamais un texte provisoire comme « À compléter ».
        var manquantes = new List<string>();
        Ajouter("adresse", r.Adresse);
        Ajouter("lienGoogleMaps", r.LienGoogleMaps);
        Ajouter("telephone", r.Telephone);
        if (manquantes.Count > 0)
        {
            infos["nonRenseigne"] = manquantes;
            infos["consigne"] = "Ne donne pas ces informations : dis que le gérant les communiquera et appelle passer_la_main si le client insiste.";
        }
        return JsonSerializer.Serialize(infos, Json);

        void Ajouter(string cle, string? valeur)
        {
            if (string.IsNullOrWhiteSpace(valeur) || valeur.Trim().Equals("À compléter", StringComparison.OrdinalIgnoreCase))
                manquantes.Add(cle);
            else
                infos[cle] = valeur.Trim();
        }
    }

    // JSON lisible pour le modèle : accents et « + » gardés tels quels (jamais affiché dans une page web).
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string PasserLaMainVers(Conversation conversation, JsonElement entree)
    {
        conversation.Statut = StatutConversation.ATraiter;
        var texte = entree.ValueKind == JsonValueKind.Object && entree.TryGetProperty("raison", out var raison)
            ? raison.GetString()
            : null;
        conversation.RaisonATraiter = texte is { Length: > Conversation.LongueurRaisonMax }
            ? texte[..Conversation.LongueurRaisonMax]
            : texte;
        return "Le gérant est prévenu. Dis au client, en une phrase, que le gérant va lui répondre très vite.";
    }

    private static string Prix(decimal? prix) =>
        prix is { } p ? $"{p.ToString("0.000", CultureInfo.InvariantCulture)} DT" : "sur devis";

    private static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);
}
