using System.Security.Cryptography;

namespace AounAuto.Domain.Avis;

/// <summary>
/// Demande d'avis envoyée au client le lendemain de sa visite, puis sa réponse. Une seule par passage.
/// Le client répond sans se connecter, grâce au <see cref="Jeton"/> du lien.
/// </summary>
public class DemandeAvis
{
    public const int CommentaireMaximum = 1000;
    public const int SuiviMaximum = 500;
    public const int ResultatMaximum = 300;

    /// <summary>Début de <see cref="Resultat"/> quand le message n'est pas parti (voir MessagesClient).</summary>
    public const string PrefixeEchec = "échec";

    /// <summary>Le lien reste ouvert 30 jours ; le client peut corriger sa réponse pendant ce temps.</summary>
    public static readonly TimeSpan DureeLien = TimeSpan.FromDays(30);

    public Guid Id { get; set; }
    public Guid PassageId { get; set; }
    public Guid ClientId { get; set; }
    public string Jeton { get; set; } = "";
    public DateTimeOffset DemandeLe { get; set; }

    /// <summary>Comment la demande est partie : « notification (1 appareil) », « modele », « texte » ou « échec : … ».</summary>
    public string Resultat { get; set; } = "";

    /// <summary>De 1 à 5 ; null tant que le client n'a pas répondu.</summary>
    public int? Note { get; set; }
    public string? Commentaire { get; set; }
    public DateTimeOffset? RepondueLe { get; set; }

    /// <summary>Le gérant a été prévenu de cette note basse (une seule fois).</summary>
    public DateTimeOffset? AlerteLe { get; set; }

    /// <summary>Quelqu'un a rappelé le client ou réglé le problème.</summary>
    public DateTimeOffset? TraiteeLe { get; set; }
    public string? TraiteePar { get; set; }

    /// <summary>Ce qui a été fait (interne, jamais montré au client).</summary>
    public string? Suivi { get; set; }

    public bool EstOuverte(DateTimeOffset maintenant) => maintenant - DemandeLe < DureeLien;

    /// <summary>128 bits au hasard : le lien ne se devine pas.</summary>
    public static string NouveauJeton() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Réglages des avis (une seule ligne, Id = 1), modifiables par l'admin.</summary>
public class ReglagesAvis
{
    public const int JoursMinimum = 7;
    public const int JoursMaximum = 365;
    public const int LienMaximum = 500;

    public int Id { get; set; } = 1;

    /// <summary>Coupé au départ : l'admin lance lui-même l'envoi des demandes.</summary>
    public bool Actif { get; set; }

    /// <summary>
    /// Lien « Demander des avis » de la fiche Google du garage. Il est proposé à tous les clients qui répondent, quelle que soit
    /// leur note : Google interdit de ne solliciter que les clients satisfaits.
    /// </summary>
    public string? LienGoogle { get; set; }

    /// <summary>Un client fidèle n'est pas sollicité plus souvent, même s'il vient chaque semaine.</summary>
    public int JoursEntreDemandes { get; set; } = 30;

    /// <summary>Note à partir de laquelle (et en dessous) le gérant est prévenu et rappelle le client.</summary>
    public int NoteAlerte { get; set; } = 3;

    /// <summary>Lien https vers Google seulement : une faute de frappe n'envoie pas les clients ailleurs.</summary>
    public static bool LienAcceptable(string lien) =>
        lien.Length <= LienMaximum && Uri.TryCreate(lien, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && new[] { "google.com", "google.tn", "google.fr", "g.page", "goo.gl" }
            .Any(h => uri.Host == h || uri.Host.EndsWith("." + h, StringComparison.Ordinal));
}
