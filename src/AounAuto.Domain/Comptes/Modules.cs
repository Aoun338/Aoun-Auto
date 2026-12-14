namespace AounAuto.Domain.Comptes;

/// <summary>Un module de l'appli dont l'admin règle l'accès, profil par profil.</summary>
public sealed record ModuleAppli(string Cle, string Nom, string Description);

/// <summary>
/// Les modules de la journée du garage dont l'admin ouvre ou ferme l'accès à chaque profil (page « Accès des profils »).
/// L'admin a toujours tout. L'argent et les règles (tarifs, catalogue, offres, comptes, réglages, corrections de caisse)
/// restent à l'admin seul : ils ne sont pas dans cette liste.
/// </summary>
public static class Modules
{
    public const string Matin = "matin";
    public const string RendezVous = "rendez-vous";
    public const string Messages = "messages";
    public const string Atelier = "atelier";
    public const string Caisse = "caisse";
    public const string Personnel = "personnel";
    public const string Postes = "postes";
    public const string Qualite = "qualite";
    public const string AccesMecanique = "acces-mecanique";

    public static readonly IReadOnlyList<ModuleAppli> Tous =
    [
        new(Matin, "Page du matin", "Voitures du jour, qui est là, les décisions du jour"),
        new(RendezVous, "Rendez-vous", "Demandes de rendez-vous à valider ou refuser"),
        new(Messages, "Messages WhatsApp", "Conversations avec les clients, reprise de la main sur l'agent"),
        new(Atelier, "Atelier", "Toutes les voitures avec client, téléphone et montant ; réception, inspection, « prête », « payée », avantages"),
        new(Caisse, "Caisse du jour", "Recettes, dépenses, fermeture, demandes de correction"),
        new(Personnel, "Personnel", "Équipe (sans les salaires), planning, présences"),
        new(Postes, "Mon poste", "Voitures du poste, sans nom ni montant du client ; envoi au contrôle qualité"),
        new(Qualite, "Contrôle qualité", "Liste de contrôle avant la remise, validation ou retouche"),
        new(AccesMecanique, "Accès mécanique", "Répondre aux lavagistes qui demandent la mécanique pour la journée"),
    ];

    public static bool Existe(string? cle) => Tous.Any(m => m.Cle == cle);

    /// <summary>Accès de départ de chaque profil (ce que faisait l'appli avant la page des accès).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ParDefaut = new Dictionary<string, string[]>
    {
        [Roles.Gerant] = [Matin, RendezVous, Messages, Atelier, Caisse, Personnel, Postes, Qualite, AccesMecanique],
        [Roles.Employe] = [Atelier, Caisse, Postes],
        [Roles.Lavagiste] = [Postes],
        [Roles.Mecanicien] = [Postes],
        [Roles.Apprenti] = [Postes],
        [Roles.Qualite] = [Qualite],
    };
}

/// <summary>Le profil <see cref="Role"/> a accès au module <see cref="Module"/> (pas de ligne = pas d'accès).</summary>
public class DroitProfil
{
    public string Role { get; set; } = "";
    public string Module { get; set; } = "";
}
