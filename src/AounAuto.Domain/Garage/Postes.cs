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
    /// <summary>Chaque catégorie de service a son propre type de poste.</summary>
    public static TypePoste Pour(Categorie categorie) => categorie switch
    {
        Categorie.Lavage => TypePoste.Lavage,
        Categorie.Detailing => TypePoste.Detailing,
        Categorie.Mecanique => TypePoste.Mecanique,
        _ => throw new ArgumentOutOfRangeException(nameof(categorie), categorie, "Catégorie sans poste."),
    };
}
