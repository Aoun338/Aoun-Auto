using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Caisse;

public sealed record ColonneResume(string Nom, decimal Recettes, decimal Depenses, decimal Benefice);

public sealed record ResumeCaisse(ColonneResume LavageDetailing, ColonneResume Mecanique, ColonneResume Commun,
    decimal TotalRecettes, decimal TotalDepenses, decimal Benefice, decimal TvaIncluse, int NombreVoitures);

/// <summary>Résumé de la caisse : deux services (lavage + detailing, mécanique) et les frais communs.</summary>
public static class CalculCaisse
{
    /// <param name="tauxTva">En pourcentage, comme dans les réglages (19 = 19 %).</param>
    public static ResumeCaisse Calculer(IEnumerable<(TypePoste Poste, decimal Montant)> recettes,
        IEnumerable<(ColonneDepense Colonne, decimal Montant)> depenses, decimal tauxTva)
    {
        var r = recettes.ToList();
        var d = depenses.ToList();
        decimal Recettes(TypePoste p) => r.Where(x => x.Poste == p).Sum(x => x.Montant);
        decimal Depenses(ColonneDepense c) => d.Where(x => x.Colonne == c).Sum(x => x.Montant);
        return Construire(Recettes(TypePoste.Lavage), Recettes(TypePoste.Detailing), Recettes(TypePoste.Mecanique), r.Count,
            Depenses(ColonneDepense.Lavage), Depenses(ColonneDepense.Detailing), Depenses(ColonneDepense.Mecanique),
            Depenses(ColonneDepense.Commun), tauxTva);
    }

    public static ClotureCaisse Cloturer(DateOnly jour, DateTimeOffset le, Guid par, IEnumerable<(TypePoste Poste, decimal Montant)> recettes,
        IEnumerable<(ColonneDepense Colonne, decimal Montant)> depenses)
    {
        var r = recettes.ToList();
        var d = depenses.ToList();
        return new ClotureCaisse
        {
            Jour = jour,
            FermeeLe = le,
            FermeePar = par,
            RecettesLavage = r.Where(x => x.Poste == TypePoste.Lavage).Sum(x => x.Montant),
            RecettesDetailing = r.Where(x => x.Poste == TypePoste.Detailing).Sum(x => x.Montant),
            RecettesMecanique = r.Where(x => x.Poste == TypePoste.Mecanique).Sum(x => x.Montant),
            NombreVoitures = r.Count,
            DepensesLavage = d.Where(x => x.Colonne == ColonneDepense.Lavage).Sum(x => x.Montant),
            DepensesDetailing = d.Where(x => x.Colonne == ColonneDepense.Detailing).Sum(x => x.Montant),
            DepensesMecanique = d.Where(x => x.Colonne == ColonneDepense.Mecanique).Sum(x => x.Montant),
            DepensesCommunes = d.Where(x => x.Colonne == ColonneDepense.Commun).Sum(x => x.Montant),
        };
    }

    public static ResumeCaisse Depuis(ClotureCaisse c, decimal tauxTva) => Construire(c.RecettesLavage, c.RecettesDetailing,
        c.RecettesMecanique, c.NombreVoitures, c.DepensesLavage, c.DepensesDetailing, c.DepensesMecanique, c.DepensesCommunes, tauxTva);

    private static ResumeCaisse Construire(decimal rLavage, decimal rDetailing, decimal rMecanique, int voitures,
        decimal dLavage, decimal dDetailing, decimal dMecanique, decimal dCommun, decimal tauxTva)
    {
        var lavage = Colonne("Lavage + detailing", rLavage + rDetailing, dLavage + dDetailing);
        var mecanique = Colonne("Mécanique", rMecanique, dMecanique);
        var commun = Colonne("Commun", 0m, dCommun);
        var recettes = lavage.Recettes + mecanique.Recettes;
        var depenses = lavage.Depenses + mecanique.Depenses + commun.Depenses;
        var tva = Arrondir(recettes * tauxTva / (100m + tauxTva));
        return new ResumeCaisse(lavage, mecanique, commun, recettes, depenses, recettes - depenses, tva, voitures);
    }

    private static ColonneResume Colonne(string nom, decimal recettes, decimal depenses) =>
        new(nom, Arrondir(recettes), Arrondir(depenses), Arrondir(recettes - depenses));

    private static decimal Arrondir(decimal montant) => Math.Round(montant, 3, MidpointRounding.AwayFromZero);
}
