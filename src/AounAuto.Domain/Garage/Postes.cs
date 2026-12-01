using AounAuto.Domain.Catalogue;

namespace AounAuto.Domain.Garage;

public enum TypePoste
{
    /// <summary>Lavage et detailing.</summary>
    Lavage = 1,
    Mecanique = 2,
}

public static class Postes
{
    /// <summary>Le detailing se fait sur le poste de lavage.</summary>
    public static TypePoste Pour(Categorie categorie) =>
        categorie == Categorie.Mecanique ? TypePoste.Mecanique : TypePoste.Lavage;
}
