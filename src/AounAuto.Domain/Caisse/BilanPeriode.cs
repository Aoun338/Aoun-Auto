using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Caisse;

/// <summary>Période du tableau de bord de l'admin.</summary>
public enum Periode
{
    Jour = 1,
    /// <summary>Du lundi au dimanche.</summary>
    Semaine = 2,
    Mois = 3,
}

/// <summary>Jours du <see cref="Du"/> au <see cref="Au"/>, bornes comprises (heure de Tunis).</summary>
public readonly record struct Intervalle(DateOnly Du, DateOnly Au)
{
    public int NombreJours => Au.DayNumber - Du.DayNumber + 1;
}

public static class Periodes
{
    /// <summary>La période qui contient <paramref name="reference"/>, arrêtée à <paramref name="aujourdhui"/> si elle est en cours.</summary>
    public static Intervalle Courante(Periode periode, DateOnly reference, DateOnly aujourdhui)
    {
        var (du, au) = periode switch
        {
            Periode.Jour => (reference, reference),
            Periode.Semaine => (Lundi(reference), Lundi(reference).AddDays(6)),
            Periode.Mois => (new DateOnly(reference.Year, reference.Month, 1),
                new DateOnly(reference.Year, reference.Month, DateTime.DaysInMonth(reference.Year, reference.Month))),
            _ => throw new ArgumentOutOfRangeException(nameof(periode)),
        };
        return new Intervalle(du, au > aujourdhui && du <= aujourdhui ? aujourdhui : au);
    }

    /// <summary>
    /// La période d'avant, à durée comparable : un mois en cours au 11 se compare au 1er–11 du mois d'avant,
    /// une semaine en cours au jeudi au lundi–jeudi d'avant.
    /// </summary>
    public static Intervalle Precedente(Periode periode, Intervalle courante)
    {
        switch (periode)
        {
            case Periode.Jour:
                return new Intervalle(courante.Du.AddDays(-1), courante.Du.AddDays(-1));
            case Periode.Semaine:
                return new Intervalle(courante.Du.AddDays(-7), courante.Au.AddDays(-7));
            case Periode.Mois:
                var du = courante.Du.AddMonths(-1);
                var dernier = new DateOnly(du.Year, du.Month, DateTime.DaysInMonth(du.Year, du.Month));
                var au = du.AddDays(courante.NombreJours - 1);
                return new Intervalle(du, au > dernier ? dernier : au);
            default:
                throw new ArgumentOutOfRangeException(nameof(periode));
        }
    }

    private static DateOnly Lundi(DateOnly jour) => jour.AddDays(-(((int)jour.DayOfWeek + 6) % 7));
}

/// <param name="Marge">Bénéfice ÷ recettes en pour cent, null sans recette.</param>
public sealed record BilanService(TypePoste Poste, string Nom, decimal Recettes, decimal Depenses, decimal Benefice, int NombreVoitures, decimal? Marge);

/// <param name="Services">Lavage, detailing et mécanique, chacun avec ses dépenses propres.</param>
/// <param name="DepensesCommunes">Loyer, eau, électricité… comptées dans le bénéfice total, pas dans un service.</param>
/// <param name="Remises">Ce que les offres fidélité ont coûté (prix normal − prix payé).</param>
public sealed record Bilan(List<BilanService> Services, decimal DepensesCommunes, decimal TotalRecettes, decimal TotalDepenses,
    decimal Benefice, decimal? Marge, int NombreVoitures, decimal? PanierMoyen, decimal Remises);

/// <summary>Bilan d'une période : mêmes règles que la caisse du jour (recettes = voitures payées, dépenses TTC).</summary>
public static class CalculBilan
{
    private static readonly (TypePoste Poste, ColonneDepense Colonne, string Nom)[] Ordre =
    [
        (TypePoste.Lavage, ColonneDepense.Lavage, "Lavage"),
        (TypePoste.Detailing, ColonneDepense.Detailing, "Detailing"),
        (TypePoste.Mecanique, ColonneDepense.Mecanique, "Mécanique"),
    ];

    /// <param name="recettes">Montant payé et, si une offre a servi, le prix avant remise.</param>
    public static Bilan Calculer(IEnumerable<(TypePoste Poste, decimal Montant, decimal? AvantRemise)> recettes,
        IEnumerable<(ColonneDepense Colonne, decimal Montant)> depenses)
    {
        var r = recettes.ToList();
        var d = depenses.ToList();
        var services = Ordre.Select(o =>
        {
            var duPoste = r.Where(x => x.Poste == o.Poste).ToList();
            var rec = Arrondir(duPoste.Sum(x => x.Montant));
            var dep = Arrondir(d.Where(x => x.Colonne == o.Colonne).Sum(x => x.Montant));
            return new BilanService(o.Poste, o.Nom, rec, dep, rec - dep, duPoste.Count, Marge(rec, rec - dep));
        }).ToList();
        var communes = Arrondir(d.Where(x => x.Colonne == ColonneDepense.Commun).Sum(x => x.Montant));
        var totalRecettes = services.Sum(s => s.Recettes);
        var totalDepenses = services.Sum(s => s.Depenses) + communes;
        var benefice = totalRecettes - totalDepenses;
        return new Bilan(services, communes, totalRecettes, totalDepenses, benefice, Marge(totalRecettes, benefice), r.Count,
            r.Count == 0 ? null : Arrondir(totalRecettes / r.Count),
            Arrondir(r.Sum(x => x.AvantRemise is { } avant ? avant - x.Montant : 0m)));
    }

    /// <summary>Évolution en pour cent par rapport à la période d'avant, null si elle était à zéro.</summary>
    public static decimal? Evolution(decimal maintenant, decimal avant) =>
        avant == 0m ? null : Math.Round((maintenant - avant) * 100m / Math.Abs(avant), 0, MidpointRounding.AwayFromZero);

    private static decimal? Marge(decimal recettes, decimal benefice) =>
        recettes == 0m ? null : Math.Round(benefice * 100m / recettes, 0, MidpointRounding.AwayFromZero);

    private static decimal Arrondir(decimal montant) => Math.Round(montant, 3, MidpointRounding.AwayFromZero);
}
