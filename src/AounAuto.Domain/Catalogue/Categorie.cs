namespace AounAuto.Domain.Catalogue;

/// <summary>Famille de service proposée par le garage.</summary>
public enum Categorie
{
    Lavage = 1,
    Detailing = 2,
    Mecanique = 3,

    /// <summary>À part de la mécanique : un garage peut proposer la vidange sans les réparations. Même poste.</summary>
    Vidange = 4,
}
