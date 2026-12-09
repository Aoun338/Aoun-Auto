namespace AounAuto.Domain.Catalogue;

/// <summary>
/// Option ajoutable à un service : prix fixe, supplément en pourcentage, ou sur devis (ni l'un ni l'autre).
/// </summary>
public class OptionService
{
    public int Id { get; private set; }
    public string Nom { get; private set; } = "";
    public decimal? PrixFixe { get; private set; }
    public decimal? PourcentageSupplement { get; private set; }
    public bool Actif { get; set; } = true;
    public int Ordre { get; private set; }

    public bool EstSurDevis => PrixFixe is null && PourcentageSupplement is null;

    private OptionService() { }

    public static OptionService Creer(string nom, decimal? prixFixe, decimal? pourcentage, int ordre)
    {
        Verifier(nom, prixFixe, pourcentage);
        return new OptionService { Nom = nom.Trim(), PrixFixe = prixFixe, PourcentageSupplement = pourcentage, Ordre = ordre };
    }

    public void Modifier(string nom, decimal? prixFixe, decimal? pourcentage, bool actif)
    {
        Verifier(nom, prixFixe, pourcentage);
        Nom = nom.Trim();
        PrixFixe = prixFixe;
        PourcentageSupplement = pourcentage;
        Actif = actif;
    }

    private static void Verifier(string nom, decimal? prixFixe, decimal? pourcentage)
    {
        if (string.IsNullOrWhiteSpace(nom))
            throw new ArgumentException("Le nom de l'option est obligatoire.");
        if (prixFixe is not null && pourcentage is not null)
            throw new ArgumentException("Une option a soit un prix fixe, soit un pourcentage, pas les deux.");
        if (prixFixe < 0 || pourcentage < 0)
            throw new ArgumentException("Un prix ou un pourcentage ne peut pas être négatif.");
    }
}
