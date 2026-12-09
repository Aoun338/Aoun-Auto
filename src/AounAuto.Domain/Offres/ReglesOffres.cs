using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;

namespace AounAuto.Domain.Offres;

/// <summary>Un passage payé, vu par les offres.</summary>
public readonly record struct PassageCompte(Guid Id, TypePoste Poste, decimal Montant, DateTimeOffset PayeeLe);

/// <summary>Règles des offres, sans base de données. Les offres se cumulent ; un passage payé 0 DT ne compte jamais.</summary>
public static class ReglesOffres
{
    /// <summary>Tampons actuels de la carte : passages comptés moins ceux déjà convertis en bons.</summary>
    public static int Tampons(Offre carte, IEnumerable<PassageCompte> payesDepuisInscription, int bonsDejaCrees)
    {
        var comptes = payesDepuisInscription.Count(p => Compte(carte, p));
        return Math.Max(0, comptes - bonsDejaCrees * (carte.NombrePassages ?? 1));
    }

    /// <summary>Nombre de bons que ce paiement fait naître pour cette offre.</summary>
    /// <param name="passagesComptesAvant">Passages déjà comptés pour cette offre (carte), sans celui-ci.</param>
    public static int BonsACreer(Offre offre, PassageCompte paye, int passagesComptesAvant, bool peutEntrer,
        DateTimeOffset maintenant)
    {
        if (!peutEntrer || !offre.EstEnCours(maintenant) || !Compte(offre, paye))
            return 0;
        return offre.Declencheur switch
        {
            TypeDeclencheur.CumulPassages when offre.NombrePassages is > 0 and var n => (passagesComptesAvant + 1) % n == 0 ? 1 : 0,
            TypeDeclencheur.ApresPassage => offre.Quantite,
            _ => 0,
        };
    }

    public static bool PeutEntrer(Offre offre, int participants, bool dejaInscrit) =>
        dejaInscrit || offre.MaxClients is null || participants < offre.MaxClients;

    public static decimal MontantApres(TypeCadeau cadeau, decimal? pourcentage, decimal montantAvant) => cadeau switch
    {
        TypeCadeau.PassageOffert => 0m,
        TypeCadeau.Remise => Math.Round(montantAvant * (1 - (pourcentage ?? 0m) / 100m), 3, MidpointRounding.AwayFromZero),
        _ => montantAvant,
    };

    public static bool SAppliqueAuPoste(Offre offre, TypePoste poste) => offre.PosteCadeau is null || offre.PosteCadeau == poste;

    /// <summary>Le mois de naissance de l'année donnée, de minuit à Tunis au 1er du mois suivant.</summary>
    public static (DateTimeOffset Debut, DateTimeOffset Fin) MoisAnniversaire(DateOnly naissance, int annee)
    {
        var premier = new DateOnly(annee, naissance.Month, 1);
        return (HeureTunisie.Le(premier, TimeOnly.MinValue), HeureTunisie.Le(premier.AddMonths(1), TimeOnly.MinValue));
    }

    private static bool Compte(Offre offre, PassageCompte paye) => paye.Montant > 0 && paye.Poste == offre.PosteDeclencheur;
}
