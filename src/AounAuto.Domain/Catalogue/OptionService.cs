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
        if (prixFixe is not null && pourcentage is not null)
            throw new ArgumentException("Une option a soit un prix fixe, soit un pourcentage, pas les deux.");
        if (prixFixe < 0 || pourcentage < 0)
            throw new ArgumentException("Un prix ou un pourcentage ne peut pas être négatif.");

        return new OptionService { Nom = nom, PrixFixe = prixFixe, PourcentageSupplement = pourcentage, Ordre = ordre };
    }
}
