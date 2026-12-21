using System.Text.RegularExpressions;

namespace AounAuto.Domain.EspaceClient;

/// <summary>
/// Téléphone ou ordinateur depuis lequel un client a ouvert l'appli (par exemple en scannant le QR code du garage).
/// Sert à reconnaître un client qui revient et à vérifier une fiche ; rien n'est utilisé pour suivre le client ailleurs.
/// </summary>
public class AppareilClient
{
    public const int IdentifiantMax = 64;
    public const int UserAgentMax = 400;

    public Guid Id { get; set; }
    public Guid ClientId { get; set; }

    /// <summary>Tiré au hasard par le navigateur et gardé chez lui : le même appareil revient avec le même.</summary>
    public string Identifiant { get; set; } = "";

    /// <summary>Android, iPhone, iPad, Windows, Mac, Linux ou Autre.</summary>
    public string Plateforme { get; set; } = "";

    /// <summary>Chrome, Safari, Samsung Internet, Firefox, Edge, Opera ou Autre.</summary>
    public string Navigateur { get; set; } = "";

    /// <summary>Modèle du téléphone quand le navigateur le donne (Chrome sur Android), sinon vide.</summary>
    public string? Modele { get; set; }

    /// <summary>Appli ouverte depuis l'écran d'accueil (installée), et non dans un onglet.</summary>
    public bool Installee { get; set; }

    public string UserAgent { get; set; } = "";
    public DateTimeOffset PremiereVisiteLe { get; set; }
    public DateTimeOffset DerniereVisiteLe { get; set; }
    public int Visites { get; set; }
}

/// <summary>Abonnement aux notifications du navigateur (Web Push) d'un appareil du client.</summary>
public class AbonnementPush
{
    public const int EndpointMax = 1000;

    public Guid Id { get; set; }
    public Guid ClientId { get; set; }

    /// <summary>Adresse du service de notifications du navigateur (Google, Apple, Mozilla…), unique par appareil.</summary>
    public string Endpoint { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
    public string? IdentifiantAppareil { get; set; }
    public DateTimeOffset CreeLe { get; set; }
    public DateTimeOffset? DernierEnvoiLe { get; set; }
}

/// <summary>Carte fidélité ajoutée à un portefeuille du téléphone (Google Wallet aujourd'hui).</summary>
public class CarteWallet
{
    public const string Google = "google";

    public Guid ClientId { get; set; }
    public string Fournisseur { get; set; } = Google;

    /// <summary>Identifiant de la carte chez le fournisseur (« idEmetteur.client »).</summary>
    public string ObjetId { get; set; } = "";
    public DateTimeOffset CreeLe { get; set; }
    public DateTimeOffset? MiseAJourLe { get; set; }
}

/// <summary>Clé générée et gardée par le serveur (par exemple les clés VAPID des notifications).</summary>
public class CleServeur
{
    public const string VapidPublique = "vapid-publique";
    public const string VapidPrivee = "vapid-privee";

    public string Nom { get; set; } = "";
    public string Valeur { get; set; } = "";
}

/// <summary>Lit la plateforme et le navigateur dans l'en-tête User-Agent (sans bibliothèque, règles simples).</summary>
public static partial class DescriptionAppareil
{
    public static (string Plateforme, string Navigateur) Lire(string? userAgent)
    {
        var ua = userAgent ?? "";
        var plateforme =
            ua.Contains("iPhone", StringComparison.Ordinal) ? "iPhone"
            : ua.Contains("iPad", StringComparison.Ordinal) ? "iPad"
            : ua.Contains("Android", StringComparison.Ordinal) ? "Android"
            : ua.Contains("Windows", StringComparison.Ordinal) ? "Windows"
            : ua.Contains("Macintosh", StringComparison.Ordinal) ? "Mac"
            : ua.Contains("Linux", StringComparison.Ordinal) ? "Linux"
            : "Autre";
        // L'ordre compte : Edge, Opera et Samsung Internet se présentent aussi comme « Chrome » et « Safari ».
        var navigateur =
            ua.Contains("SamsungBrowser", StringComparison.Ordinal) ? "Samsung Internet"
            : ua.Contains("EdgA/", StringComparison.Ordinal) || ua.Contains("EdgiOS/", StringComparison.Ordinal) || ua.Contains("Edg/", StringComparison.Ordinal) ? "Edge"
            : ua.Contains("OPR/", StringComparison.Ordinal) || ua.Contains("OPiOS/", StringComparison.Ordinal) ? "Opera"
            : ua.Contains("FxiOS/", StringComparison.Ordinal) || ua.Contains("Firefox/", StringComparison.Ordinal) ? "Firefox"
            : ua.Contains("CriOS/", StringComparison.Ordinal) || ua.Contains("Chrome/", StringComparison.Ordinal) ? "Chrome"
            : ua.Contains("Safari/", StringComparison.Ordinal) ? "Safari"
            : "Autre";
        return (plateforme, navigateur);
    }

    /// <summary>Modèle annoncé par le navigateur (indice « model » de Chrome) ; vide ou suspect = rien.</summary>
    public static string? Modele(string? indique)
    {
        var modele = indique?.Trim();
        return string.IsNullOrEmpty(modele) || modele.Length > 60 || !ModeleValide().IsMatch(modele) ? null : modele;
    }

    [GeneratedRegex(@"^[\p{L}\p{N} ._()+-]+$")]
    private static partial Regex ModeleValide();
}
