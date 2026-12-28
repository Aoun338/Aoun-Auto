using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Commun;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Les outils de l'agent : ils lisent la base, l'agent n'a pas d'autre source.</summary>
public sealed partial class OutilsAgent(AounAutoDbContext db, ServiceRendezVous rendezVous)
{
    public const string CreneauxLibres = "creneaux_libres";
    public const string DemanderRdv = "demander_rdv";
    private const string FormatDebut = "yyyy-MM-dd'T'HH:mm";

    public const string MesRendezVous = "mes_rendez_vous";

    private readonly List<(string Outil, string Texte)> _fiches = [];

    /// <summary>Une demande de rendez-vous vient d'être enregistrée : on répond tout de suite, sans repasser par le modèle.</summary>
    public bool DemandeEnregistree { get; private set; }

    /// <summary>
    /// Message pour le client, entièrement écrit par le code à partir de la base (null si aucun outil n'a donné d'information).
    /// Quand il existe, le texte du modèle n'est pas envoyé : il ne peut donc fausser ni prix, ni horaire, ni rendez-vous.
    /// </summary>
    public string? Reponse => _fiches.Count == 0 ? null : string.Join("\n\n", _fiches.Select(f => f.Texte).Distinct());

    private void Fiche(string outil, string texte)
    {
        _fiches.RemoveAll(f => f.Outil == outil && outil != Catalogue);
        _fiches.Add((outil, texte));
    }

    public const string Catalogue = "catalogue";
    public const string InfosGarage = "infos_garage";
    public const string PasserLaMain = "passer_la_main";
    public const string MaVoiture = "ma_voiture";

    public static readonly IReadOnlyList<OutilDefinition> Definitions =
    [
        new(Catalogue,
            "Envoie au client les services et options avec leurs prix et durées. À appeler dès qu'il parle de services, de prix ou de durée.",
            Schema(new
            {
                type = "object",
                properties = new
                {
                    recherche = new { type = "string", description = "Mots du service voulu, par exemple « lavage complet » ; à omettre pour envoyer toute la liste." },
                },
            })),
        new(InfosGarage,
            "Envoie au client le nom, l'adresse, le lien Google Maps, téléphone, horaires d'ouverture et jours de fermeture du garage.",
            Schema(new { type = "object", properties = new { } })),
        new(MaVoiture,
            "Envoie au client l'état de ses voitures actuellement au garage (non payées) : immatriculation, travaux, étape "
            + "(reçue, en cours, prête) et montant à payer. À appeler quand le client demande où en est sa voiture ou combien il doit.",
            Schema(new { type = "object", properties = new { } })),
        new(CreneauxLibres,
            "Envoie au client jusqu'à 3 créneaux libres pour un service. À appeler quand le client veut un rendez-vous.",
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
        new(MesRendezVous,
            "Envoie au client ses rendez-vous à venir et leur état. À appeler s'il demande si son rendez-vous est confirmé ou à quelle heure il est.",
            Schema(new { type = "object", properties = new { } })),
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

    /// <summary>Sans le module Rendez-vous, l'agent n'a pas les outils de prise de rendez-vous.</summary>
    public static IReadOnlyList<OutilDefinition> Pour(EtatModules garage) => garage.Actif(Modules.RendezVous)
        ? Definitions
        : [.. Definitions.Where(d => d.Nom is not (CreneauxLibres or DemanderRdv or MesRendezVous))];

    public Task<string> ExecuterAsync(string nom, JsonElement entree, Conversation conversation, CancellationToken ct)
    {
        return AppelerAsync(nom, entree, conversation, ct);
    }

    private async Task<string> AppelerAsync(string nom, JsonElement entree, Conversation conversation, CancellationToken ct) => nom switch
    {
        Catalogue => await CatalogueAsync(entree, ct),
        InfosGarage => await InfosGarageAsync(ct),
        PasserLaMain => PasserLaMainVers(conversation, entree),
        MaVoiture => await MaVoitureAsync(conversation.ClientId, ct),
        CreneauxLibres => await CreneauxLibresAsync(entree, ct),
        DemanderRdv => await DemanderRdvAsync(entree, conversation.ClientId, ct),
        MesRendezVous => await MesRendezVousAsync(conversation.ClientId, ct),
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
        FicheCreneaux(resultat, "");
        return JsonSerializer.Serialize(new
        {
            service = resultat.Service,
            creneaux = Creneaux(resultat.Creneaux),
            consigne = "Ces créneaux sont envoyés au client. Attends son prochain message avant d'appeler demander_rdv.",
        }, Json);
    }

    private async Task<string> DemanderRdvAsync(JsonElement entree, Guid clientId, CancellationToken ct)
    {
        if (DemandeEnregistree)
            return Erreur("Une demande vient déjà d'être enregistrée : une seule par message.");
        if (_fiches.Any(f => f.Outil == CreneauxLibres))
            return Erreur("Le client n'a pas encore choisi : attends son prochain message.");
        if (LireDebut(Champ(entree, "debut"), rendezVous.Aujourdhui) is not { } local)
            return Erreur($"Créneau illisible. Rappelle demander_rdv avec debut au format AAAA-MM-JJTHH:MM, par exemple {rendezVous.Aujourdhui:yyyy-MM-dd}T09:00.");

        var debut = new DateTimeOffset(local, HeureTunisie.Decalage);
        var service = Champ(entree, "service") ?? "";
        var resultat = await rendezVous.DemanderAsync(clientId, service, debut, ct);
        if (resultat.CreneauIndisponible)
        {
            // Le modèle se trompe parfois d'année : on lui rend la date du jour et de vrais créneaux.
            var libres = await rendezVous.ProposerAsync(service, null, ct);
            if (libres.Creneaux.Count > 0)
                FicheCreneaux(libres, "Ce créneau n'est pas disponible. ");
            return JsonSerializer.Serialize(new
            {
                erreur = resultat.Erreur,
                dateDuJour = rendezVous.Aujourdhui.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                creneaux = Creneaux(libres.Creneaux),
                consigne = "Ces créneaux sont envoyés au client. Attends son choix.",
            }, Json);
        }
        if (resultat.Id is null)
            return Erreur(resultat.Erreur ?? "Demande impossible : appelle passer_la_main.");

        DemandeEnregistree = true;
        var rdv = $"{resultat.Service}, {ServiceRendezVous.Format(debut)}";
        Fiche(DemanderRdv, resultat.Statut == StatutRdv.Valide
            ? $"Votre rendez-vous est déjà confirmé : {rdv}."
            : $"Votre demande de rendez-vous est transmise au garage : {rdv}. "
              + "Elle est en attente : vous recevrez un message ici dès que le gérant aura répondu.");
        return JsonSerializer.Serialize(new { statut = "enregistré, le client est informé" }, Json);
    }

    private async Task<string> MesRendezVousAsync(Guid clientId, CancellationToken ct)
    {
        var liste = await rendezVous.DuClientAsync(clientId, ct);
        Fiche(MesRendezVous, liste.Count == 0
            ? "Nous n'avons aucun rendez-vous à venir à votre numéro."
            : string.Join('\n', liste.Select(r => $"{r.Service.Nom}, {ServiceRendezVous.Format(r.Debut)} : " + r.Statut switch
            {
                StatutRdv.Valide => "confirmé",
                StatutRdv.ARappeler => "pas possible, le garage va vous appeler",
                _ => "en attente de la réponse du gérant",
            })));
        return JsonSerializer.Serialize(new { resultat = "envoyé au client" }, Json);
    }

    private void FicheCreneaux(ResultatCreneaux resultat, string debut) => Fiche(CreneauxLibres,
        $"{debut}Créneaux libres pour {resultat.Service} :\n"
        + string.Join('\n', resultat.Creneaux.Select(c => "- " + ServiceRendezVous.Format(c)))
        + "\nLequel vous convient ?");

    /// <summary>
    /// Lit le créneau donné par le modèle : format demandé, ou texte affiché au client (« jeudi 03/12 à 09:00 »),
    /// pris alors à la prochaine date correspondante. Null si le texte n'est pas exactement un créneau.
    /// </summary>
    public static DateTime? LireDebut(string? texte, DateOnly aujourdhui)
    {
        if (DateTime.TryParseExact(texte, [FormatDebut, "yyyy-MM-dd HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var complet))
            return complet;

        var m = CreneauAffiche().Match(texte ?? "");
        if (!m.Success)
            return null;
        var anneeDonnee = m.Groups["annee"].Success;
        int[] annees = anneeDonnee
            ? [int.Parse(m.Groups["annee"].Value, CultureInfo.InvariantCulture)]
            : [aujourdhui.Year, aujourdhui.Year + 1];
        foreach (var annee in annees)
            if (DateTime.TryParseExact($"{annee:0000}-{m.Groups["mois"].Value}-{m.Groups["jour"].Value} {m.Groups["heure"].Value}", "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var lu) && (anneeDonnee || DateOnly.FromDateTime(lu) >= aujourdhui))
                return lu;
        return null;
    }

    [GeneratedRegex(@"^\s*(?:\p{L}+\s+)?(?<jour>[0-9]{2})/(?<mois>[0-9]{2})(?:[/\s]+(?<annee>[0-9]{4}))?(?:\s+[àa])?\s+(?<heure>[0-9]{2}:[0-9]{2})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CreneauAffiche();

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
        Fiche(MaVoiture, passages.Count == 0
            ? "Aucune voiture n'est enregistrée au garage pour votre numéro."
            : string.Join('\n', passages.Select(p =>
                $"Voiture {p.Vehicule.Immatriculation} ({p.Travaux}) : {EtapesFrancais.Nom(p.Etape)}. "
                + (p.MontantTtc is { } m ? $"Montant : {Dinars(m)}." : "Montant pas encore fixé."))));
        return JsonSerializer.Serialize(new { voitures = passages.Count, resultat = "état envoyé au client" }, Json);
    }

    /// <summary>Noms du catalogue, pour les reconnaître dans le texte du modèle.</summary>
    public async Task<List<string>> NomsArticlesAsync(CancellationToken ct) =>
        [.. await db.Services.AsNoTracking().Where(s => s.Actif).Select(s => s.Nom).ToListAsync(ct), // même éteints : le modèle ne doit pas les citer
         .. await db.Options.AsNoTracking().Where(o => o.Actif).Select(o => o.Nom).ToListAsync(ct)];

    private async Task<string> CatalogueAsync(JsonElement entree, CancellationToken ct)
    {
        var proposees = (await db.ModulesGarageAsync(ct)).Categories;
        var articles = (await db.Services.AsNoTracking().Where(s => s.Actif && proposees.Contains(s.Categorie)).ToListAsync(ct))
            .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre)
            .Select(s => (s.Nom, Ligne: $"- {s.Nom} : {(s.PrixTtc is { } p ? Dinars(p) : "sur devis")}"
                                        + (s.DureeMinutes is { } d ? $" ({d} min)" : "")))
            .Concat((await db.Options.AsNoTracking().Where(o => o.Actif).OrderBy(o => o.Ordre).ToListAsync(ct))
                .Select(o => (o.Nom, Ligne: $"- Option {o.Nom} : " + (o.PourcentageSupplement is { } pourcent
                    ? $"+{pourcent.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',')} % du prix du service"
                    : o.PrixFixe is { } fixe ? Dinars(fixe) : "sur devis"))))
            .ToList();

        // Recherche par mots ; si rien ne correspond, toute la liste part : le client y trouve toujours le bon prix.
        var mots = TexteSimple.Simplifier(Champ(entree, "recherche") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var trouves = mots.Length == 0 ? [] : articles.Where(a => mots.All(m => TexteSimple.Simplifier(a.Nom).Contains(m, StringComparison.Ordinal))).ToList();
        Fiche(Catalogue, "Nos prix TTC :\n" + string.Join('\n', (trouves.Count > 0 ? trouves : articles).Select(a => a.Ligne)));
        return JsonSerializer.Serialize(new { noms = articles.Select(a => a.Nom), resultat = "prix et durées envoyés au client" }, Json);
    }

    private async Task<string> InfosGarageAsync(CancellationToken ct)
    {
        var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var lignes = new List<string> { r.Nom };
        // Seules les valeurs vraiment renseignées partent : jamais un texte provisoire comme « À compléter ».
        lignes.Add(r.AdresseRenseignee ? $"Adresse : {r.Adresse.Trim()}" : "Adresse : le gérant vous la communiquera.");
        if (!string.IsNullOrWhiteSpace(r.LienGoogleMaps))
            lignes.Add($"Plan : {r.LienGoogleMaps.Trim()}");
        if (!string.IsNullOrWhiteSpace(r.Telephone))
            lignes.Add($"Téléphone : {r.Telephone.Trim()}");
        lignes.Add($"Horaires : {r.Ouverture.ToString("HH:mm", CultureInfo.InvariantCulture)} à {r.Fermeture.ToString("HH:mm", CultureInfo.InvariantCulture)}");
        if (r.JoursFermeture.Length > 0)
            lignes.Add($"Fermé : {string.Join(", ", r.JoursFermeture.Select(JoursFrancais.Nom)).ToLowerInvariant()}");
        Fiche(InfosGarage, string.Join('\n', lignes));
        return JsonSerializer.Serialize(new
        {
            resultat = "envoyé au client",
            consigne = r.AdresseRenseignee ? null : "L'adresse n'est pas renseignée : appelle passer_la_main si le client la demande.",
        }, Json);
    }

    // JSON lisible pour le modèle : accents et « + » gardés tels quels (jamais affiché dans une page web).
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private string PasserLaMainVers(Conversation conversation, JsonElement entree)
    {
        conversation.Statut = StatutConversation.ATraiter;
        var texte = entree.ValueKind == JsonValueKind.Object && entree.TryGetProperty("raison", out var raison)
            ? raison.GetString()
            : null;
        conversation.RaisonATraiter = texte is { Length: > Conversation.LongueurRaisonMax }
            ? texte[..Conversation.LongueurRaisonMax]
            : texte;
        Fiche(PasserLaMain, "Votre message est transmis au gérant, il vous répond très vite.");
        return "Le gérant est prévenu et le client est informé.";
    }

    /// <summary>« 35 DT » ou « 47,500 DT ».</summary>
    private static string Dinars(decimal montant) =>
        montant.ToString(montant == decimal.Truncate(montant) ? "0" : "0.000", CultureInfo.InvariantCulture).Replace('.', ',') + " DT";

    private static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);
}
