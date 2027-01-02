using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;

namespace AounAuto.UI.Services;

/// <summary>Textes français de l'entretien des machines, et lecture des photos.</summary>
public static class NomsMachines
{
    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    public static string Frequence(int nombre, string unite) => (unite, nombre) switch
    {
        ("Jour", 1) => "Chaque jour",
        ("Semaine", 1) => "Chaque semaine",
        ("Mois", 1) => "Chaque mois",
        ("Mois", 12) => "Une fois par an",
        ("Jour", _) => $"Tous les {nombre} jours",
        ("Semaine", _) => $"Toutes les {nombre} semaines",
        _ => $"Tous les {nombre} mois",
    };

    public static string Quand(DateOnly echeance, DateOnly jour) => (echeance.DayNumber - jour.DayNumber) switch
    {
        0 => "aujourd'hui",
        1 => "demain",
        -1 => "hier",
        < 0 and var n => $"il y a {-n} jours",
        <= 7 and var n => $"dans {n} jours",
        _ => "le " + Date(echeance, jour),
    };

    public static string Date(DateOnly d, DateOnly jour) => d.ToString(d.Year == jour.Year ? "d MMMM" : "d MMMM yyyy", Francais);

    public static string Moment(DateTimeOffset le)
    {
        var t = le.ToOffset(TimeSpan.FromHours(1));
        return t.ToString("dd/MM 'à' HH:mm", CultureInfo.InvariantCulture);
    }

    public static string Duree(DateTimeOffset debut, DateTimeOffset fin)
    {
        var d = fin - debut;
        return d.TotalDays >= 2 ? $"{(int)d.TotalDays} jours" : d.TotalHours >= 1 ? $"{(int)d.TotalHours} h" : $"{Math.Max(1, (int)d.TotalMinutes)} min";
    }

    public static string Mesure(decimal valeur, string? unite) => $"{valeur.ToString("0.###", Francais)} {unite}".TrimEnd();

    /// <summary>« 20 mg/L au maximum », « entre 2 et 4 bar » ; null sans limite.</summary>
    public static string? Limites(decimal? min, decimal? max, string? unite) => (min, max) switch
    {
        ({ } a, { } b) => $"entre {Mesure(a, null)} et {Mesure(b, unite)}",
        ({ } a, null) => $"{Mesure(a, unite)} au minimum",
        (null, { } b) => $"{Mesure(b, unite)} au maximum",
        _ => null,
    };

    /// <summary>La photo réduite dans le navigateur : environ 300 Ko, rapide en 4G.</summary>
    public static async Task<byte[]> ReduireAsync(IBrowserFile fichier)
    {
        var reduite = await fichier.RequestImageFileAsync("image/jpeg", 1600, 1600);
        using var memoire = new MemoryStream();
        await using (var flux = reduite.OpenReadStream(2 * 1024 * 1024))
            await flux.CopyToAsync(memoire);
        return memoire.ToArray();
    }
}
