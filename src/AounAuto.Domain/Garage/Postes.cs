using AounAuto.Domain.Catalogue;

namespace AounAuto.Domain.Garage;

public enum TypePoste
{
    Lavage = 1,
    Mecanique = 2,
    Detailing = 3,
}

public static class Postes
{
    /// <summary>Poste de chaque catégorie de service ; la vidange se fait sur le poste mécanique.</summary>
    public static TypePoste Pour(Categorie categorie) => categorie switch
    {
        Categorie.Lavage => TypePoste.Lavage,
        Categorie.Detailing => TypePoste.Detailing,
        Categorie.Mecanique or Categorie.Vidange => TypePoste.Mecanique,
        _ => throw new ArgumentOutOfRangeException(nameof(categorie), categorie, "Catégorie sans poste."),
    };
}
