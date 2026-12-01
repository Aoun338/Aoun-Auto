using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Les outils de l'agent : ils lisent la base, l'agent n'a pas d'autre source.</summary>
public sealed class OutilsAgent(AounAutoDbContext db, ServiceRendezVous rendezVous)
{
    public const string CreneauxLibres = "creneaux_libres";
    public const string DemanderRdv = "demander_rdv";
    private const string FormatDebut = "yyyy-MM-dd'T'HH:mm";

    /// <summary>
    /// Réponse écrite par le code après une demande de rendez-vous : le modèle ne rédige pas ce message,
    /// il ne peut donc pas annoncer par erreur un rendez-vous « confirmé ».
    /// </summary>
    public string? ReponseImposee { get; private set; }

    // Outils consultés pendant cette réponse : un prix cité sans les avoir appelés est inventé ou périmé.
    private readonly HashSet<string> _outilsAppeles = [];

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
        new(CreneauxLibres,
            "Propose jusqu'à 3 créneaux libres pour un service. À appeler quand le client veut un rendez-vous.",
            Schema(new
            {
                type = "object",
                properties = new
                {
                    service = new { type = "string", description = "Nom exact du service dans le catalogue." },
                    jour = new { type = "string", description = "Jour souhaité au format AAAA-MM-JJ ; à omettre si le client n'a pas de préférence." },
                },
                required = new[] { "service" },
            })),
        new(DemanderRdv,
            "Enregistre une demande de rendez-vous, que le gérant doit ensuite valider. "
            + "À appeler seulement quand le client a choisi un créneau renvoyé par creneaux_libres.",
            Schema(new
            {
                type = "object",
                properties = new
                {
                    service = new { type = "string", description = "Nom exact du service dans le catalogue." },
                    debut = new { type = "string", description = "Champ debut du créneau choisi, tel que renvoyé par creneaux_libres." },
                },
                required = new[] { "service", "debut" },
            })),
        new(PasserLaMain,
            "Transmet la conversation au gérant. À utiliser pour tout ce que les autres outils ne couvrent pas : "
            + "changer ou annuler un rendez-vous, réclamation, négociation de prix, demande particulière.",
            Schema(new
            {
                type = "object",
                properties = new { raison = new { type = "string", description = "Résumé court de la demande du client." } },
                required = new[] { "raison" },
            })),
    ];

    public Task<string> ExecuterAsync(string nom, JsonElement entree, Conversation conversation, CancellationToken ct)
    {
        _outilsAppeles.Add(nom);
        return AppelerAsync(nom, entree, conversation, ct);
    }

    private async Task<string> AppelerAsync(string nom, JsonElement entree, Conversation conversation, CancellationToken ct) => nom switch
    {
        Catalogue => await CatalogueAsync(ct),
        InfosGarage => await InfosGarageAsync(ct),
        PasserLaMain => PasserLaMainVers(conversation, entree),
        MaVoiture => await MaVoitureAsync(conversation.ClientId, ct),
        CreneauxLibres => await CreneauxLibresAsync(entree, ct),
        DemanderRdv => await DemanderRdvAsync(entree, conversation.ClientId, ct),
        _ => $"Outil inconnu : {nom}.",
    };

    private async Task<string> CreneauxLibresAsync(JsonElement entree, CancellationToken ct)
    {
        DateOnly? jour = null;
        if (Champ(entree, "jour") is { Length: > 0 } texte)
        {
            if (!DateOnly.TryParseExact(texte, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lu))
                return Erreur("Jour illisible : utilise le format AAAA-MM-JJ.");
            jour = lu;
        }

        var resultat = await rendezVous.ProposerAsync(Champ(entree, "service") ?? "", jour, ct);
        if (resultat.Erreur is not null)
            return Erreur(resultat.Erreur);
        if (resultat.Creneaux.Count == 0)
            return Erreur(jour is null
                ? "Aucun créneau libre : appelle passer_la_main."
                : "Aucun créneau libre ce jour-là : propose un autre jour.");
        return JsonSerializer.Serialize(new
        {
            service = resultat.Service,
            creneaux = Creneaux(resultat.Creneaux),
            consigne = "Propose ces créneaux au client et attends son choix avant d'appeler demander_rdv.",
        }, Json);
    }

    private async Task<string> DemanderRdvAsync(JsonElement entree, Guid clientId, CancellationToken ct)
    {
        if (!DateTime.TryParseExact(Champ(entree, "debut"), [FormatDebut, "yyyy-MM-dd HH:mm", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return Erreur("Créneau illisible : reprends le champ debut renvoyé par creneaux_libres.");

        var debut = new DateTimeOffset(local, HeureTunisie.Decalage);
        var service = Champ(entree, "service") ?? "";
        var resultat = await rendezVous.DemanderAsync(clientId, service, debut, ct);
        if (resultat.CreneauIndisponible)
        {
            // Le modèle se trompe parfois d'année : on lui rend la date du jour et de vrais créneaux.
            var libres = await rendezVous.ProposerAsync(service, null, ct);
            return JsonSerializer.Serialize(new
            {
                erreur = resultat.Erreur,
                dateDuJour = rendezVous.Aujourdhui.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                creneaux = Creneaux(libres.Creneaux),
                consigne = "Propose ces créneaux au client et attends son choix.",
            }, Json);
        }
        if (resultat.Erreur is not null)
            return Erreur(resultat.Erreur);

        ReponseImposee = $"Votre demande de rendez-vous du {ServiceRendezVous.Format(debut)} est transmise au garage. "
            + "Elle est en attente : vous recevrez un message ici dès que le gérant aura répondu.";
        return JsonSerializer.Serialize(new { statut = "en attente de validation par le gérant, pas confirmé" }, Json);
    }

    private static object[] Creneaux(IEnumerable<DateTimeOffset> creneaux) => creneaux.Select(c => (object)new
    {
        debut = HeureTunisie.De(c).ToString(FormatDebut, CultureInfo.InvariantCulture),
        texte = ServiceRendezVous.Format(c),
    }).ToArray();

    private static string? Champ(JsonElement entree, string nom) =>
        entree.ValueKind == JsonValueKind.Object && entree.TryGetProperty(nom, out var valeur) && valeur.ValueKind == JsonValueKind.String
            ? valeur.GetString()?.Trim()
            : null;

    private static string Erreur(string message) => JsonSerializer.Serialize(new { erreur = message }, Json);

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

    /// <summary>Premier prix (ou première durée) de la réponse qui n'est pas celui de l'article cité, sinon null.</summary>
    public async Task<string?> PrixNonVerifieAsync(string reponse, Guid clientId, CancellationToken ct)
    {
        var articles = (await db.Services.AsNoTracking().Where(s => s.Actif).ToListAsync(ct))
            .Select(s => new ArticleConnu(s.Nom, s.PrixTtc, s.DureeMinutes))
            .Concat((await db.Options.AsNoTracking().Where(o => o.Actif).ToListAsync(ct))
                .Select(o => new ArticleConnu(o.Nom, o.PrixFixe, null)))
            .ToList();
        var montantsClient = await db.Passages.AsNoTracking()
            .Where(p => p.ClientId == clientId && p.Etape != EtapePassage.Payee && p.MontantTtc != null)
            .Select(p => p.MontantTtc!.Value).ToListAsync(ct);
        return VerificateurPrix.PremierProbleme(reponse, articles, montantsClient,
            _outilsAppeles.Contains(Catalogue), _outilsAppeles.Contains(MaVoiture));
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
