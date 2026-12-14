namespace AounAuto.Domain.Comptes;

/// <summary>Les profils de l'application.</summary>
public static class Roles
{
    /// <summary>Le propriétaire : argent, prix, comptes, réglages. Voit aussi tout ce que voit le gérant.</summary>
    public const string Admin = "admin";
    /// <summary>Le chef d'atelier : rendez-vous, messages, atelier, caisse du jour. Ne touche ni aux prix ni aux comptes.</summary>
    public const string Gerant = "gerant";
    /// <summary>Le comptoir : atelier et caisse du jour.</summary>
    public const string Employe = "employe";
    /// <summary>Lavage et detailing ; la mécanique seulement le jour où le gérant l'y autorise (mécanicien absent).</summary>
    public const string Lavagiste = "lavagiste";
    /// <summary>Les voitures du poste mécanique.</summary>
    public const string Mecanicien = "mecanicien";
    /// <summary>Voit les voitures de tous les postes pour apprendre, sans changer leur avancement.</summary>
    public const string Apprenti = "apprenti";
    /// <summary>Contrôle qualité : vérifie chaque voiture avec la liste de contrôle avant qu'elle soit annoncée prête.</summary>
    public const string Qualite = "qualite";
    public const string Client = "client";

    public static readonly string[] Tous = [Admin, Gerant, Employe, Lavagiste, Mecanicien, Apprenti, Qualite, Client];

    /// <summary>Les profils que l'admin peut donner à un compte de l'équipe, dans l'ordre d'affichage.</summary>
    public static readonly string[] Equipe = [Gerant, Employe, Lavagiste, Mecanicien, Apprenti, Qualite];

    public static string Libelle(string role) => role switch
    {
        Admin => "Admin",
        Gerant => "Gérant",
        Employe => "Comptoir",
        Lavagiste => "Lavagiste",
        Mecanicien => "Mécanicien",
        Apprenti => "Apprenti",
        Qualite => "Contrôle qualité",
        Client => "Client",
        _ => role,
    };
}
