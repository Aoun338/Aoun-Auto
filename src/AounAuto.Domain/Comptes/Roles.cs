namespace AounAuto.Domain.Comptes;

/// <summary>Les trois profils de l'application.</summary>
public static class Roles
{
    public const string Gerant = "gerant";
    public const string Employe = "employe";
    public const string Client = "client";

    public static readonly string[] Tous = [Gerant, Employe, Client];
}
