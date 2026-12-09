namespace AounAuto.Domain.Garage;

/// <summary>Noms des jours en français, sans dépendre des cultures installées sur le serveur.</summary>
public static class JoursFrancais
{
    private static readonly string[] Noms = ["Dimanche", "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"];

    public static string Nom(DayOfWeek jour) => Noms[(int)jour];
}
