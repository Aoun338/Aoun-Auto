namespace AounAuto.Domain.Comptes;

/// <summary>Les profils de l'application.</summary>
public static class Roles
{
    /// <summary>Le propriétaire : argent, prix, comptes, réglages. Voit aussi tout ce que voit le gérant.</summary>
    public const string Admin = "admin";
    /// <summary>Le chef d'atelier : rendez-vous, messages, atelier, caisse du jour. Ne touche ni aux prix ni aux comptes.</summary>
    public const string Gerant = "gerant";
    public const string Employe = "employe";
    public const string Client = "client";

    public static readonly string[] Tous = [Admin, Gerant, Employe, Client];
}
