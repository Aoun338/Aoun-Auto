namespace AounAuto.Domain.Catalogue;

/// <summary>
/// Une prestation telle que le client la choisit dans l'appli (« Polissage »). Elle regroupe un ou plusieurs
/// services du catalogue (« Polissage 1 étape », « Polissage complet ») : le client choisit ensuite la formule.
/// Le prix vient toujours de la grille du service × catégorie, jamais d'ici.
/// </summary>
public sealed record Prestation(string Cle, string Nom, string Description, string Photo, int Ordre);

public static class Prestations
{
    public const string LavageExterieur = "lavage-exterieur";
    public const string LavageInterieur = "lavage-interieur";
    public const string LavageComplet = "lavage-complet";
    public const string NettoyageVapeur = "nettoyage-vapeur";
    public const string DetailingInterieur = "detailing-interieur";
    public const string DetailingComplet = "detailing-complet";
    public const string Polissage = "polissage";
    public const string ProtectionCarrosserie = "protection-carrosserie";
    public const string MecaniqueRapide = "mecanique-rapide";
    public const string RenovationPhares = "renovation-phares";
    public const string VitresTeintees = "vitres-teintees";

    public static readonly IReadOnlyList<Prestation> Toutes =
    [
        new(LavageExterieur, "Lavage extérieur", "Carrosserie, jantes et vitres lavées à la main, séchage microfibre.", "img/prestations/lavage-exterieur", 1),
        new(LavageInterieur, "Nettoyage intérieur", "Aspiration complète, plastiques, vitres intérieures et tapis : un habitacle propre et sain.", "img/prestations/lavage-interieur", 2),
        new(LavageComplet, "Lavage Premium", "Un nettoyage en profondeur, intérieur et extérieur, pour une brillance durable.", "img/prestations/lavage-complet", 3),
        new(NettoyageVapeur, "Nettoyage vapeur", "La vapeur assainit sièges, aérations et recoins sans produit agressif.", "img/prestations/nettoyage-vapeur", 4),
        new(DetailingInterieur, "Detailing intérieur", "Shampoing des sièges et moquettes, plastiques rénovés, odeurs traitées.", "img/prestations/detailing-interieur", 5),
        new(DetailingComplet, "Detailing complet", "Remise en état intérieur et extérieur, de la décontamination aux finitions.", "img/prestations/detailing-complet", 6),
        new(Polissage, "Polissage", "Correction des micro-rayures et retour de la brillance de la peinture.", "img/prestations/polissage", 7),
        new(ProtectionCarrosserie, "Protection céramique", "Une protection longue durée qui garde la peinture brillante et facile à laver.", "img/prestations/protection-carrosserie", 8),
        new(RenovationPhares, "Rénovation des phares", "Phares ternis ou jaunis remis à neuf, pour mieux voir et être vu.", "img/prestations/renovation-phares", 9),
        new(VitresTeintees, "Vitres teintées", "Un film posé à l'intérieur des vitres arrière : moins de chaleur, moins d'UV et plus de discrétion.", "img/prestations/vitres-teintees", 10),
        new(MecaniqueRapide, "Mécanique rapide", "Diagnostic, vidange, plaquettes : les interventions courantes.", "img/prestations/mecanique-rapide", 11),
    ];

    public static Prestation? Trouver(string? cle) => Toutes.FirstOrDefault(p => p.Cle == cle);
}
