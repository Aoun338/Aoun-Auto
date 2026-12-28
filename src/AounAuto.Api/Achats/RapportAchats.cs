using AounAuto.Domain.Achats;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record MontantParNomDto(string Nom, decimal Montant, int Nombre);

public sealed record RemboursementsPeriodeDto(int Demandes, decimal MontantDemande, decimal MontantApprouve, int Refusees, decimal Verse,
    int EnAttenteDecision, decimal ResteARembourser);

public sealed record StockPeriodeDto(decimal ValeurActuelle, int Produits, int SousLeSeuil, decimal Entrees, decimal SortiesVoitures,
    decimal Corrections);

public sealed record ProduitConsommeDto(string Nom, UniteProduit Unite, decimal Quantite, decimal Cout);

public sealed record ConsommationServiceDto(string Service, int Voitures, decimal Cout, decimal CoutMoyen);

/// <summary>Tableau de bord des achats et du stock sur une période (dates de Tunis, bornes comprises).</summary>
public sealed record TableauAchatsDto(DateOnly Du, DateOnly Au, decimal TotalTtc, decimal TotalHt, decimal TotalTva, decimal Timbres,
    int NombreAchats, int AValider, decimal MontantAValider, int Annules, decimal FacturesAPayer, int NombreFacturesAPayer,
    List<MontantParNomDto> ParCategorie, List<MontantParNomDto> ParFournisseur, List<MontantParNomDto> ParPayeur, List<MontantParNomDto> ParMode,
    List<MontantParNomDto> ParMois, RemboursementsPeriodeDto Remboursements, StockPeriodeDto Stock, List<ProduitConsommeDto> ProduitsConsommes,
    List<ConsommationServiceDto> ConsommationParService);

/// <summary>Une ligne d'achat pour les exports.</summary>
public sealed record AchatExport(Achat Achat, string? Fournisseur, string? MatriculeFournisseur, string Categorie, string? Employe, string SaisiPar,
    int Justificatifs, decimal? ResteAPayer, DemandeRemboursement? Demande);

/// <summary>Toutes les données d'une période, chargées une fois, pour le tableau de bord, l'Excel et le PDF.</summary>
public sealed class DonneesRapport
{
    public required string NomGarage { get; init; }
    public required DateOnly Du { get; init; }
    public required DateOnly Au { get; init; }
    public required DateTimeOffset GenereLe { get; init; }
    public required List<AchatExport> Achats { get; init; }
    public required Dictionary<Guid, Produit> Produits { get; init; }
    public required Dictionary<int, string> Categories { get; init; }
    public required List<Reglement> Reglements { get; init; }
    public required List<DemandeRemboursement> Demandes { get; init; }
    public required List<MouvementStock> Mouvements { get; init; }
    public required List<EcritureJournal> Journal { get; init; }
    public required Dictionary<Guid, string> Noms { get; init; }
    public required Dictionary<Guid, string> Employes { get; init; }
    public required Dictionary<Guid, (string Plaque, string Service)> Passages { get; init; }
    public required TableauAchatsDto Tableau { get; init; }
}

/// <summary>
/// Calcule le tableau de bord des achats et prépare les exports. Lecture seule : rien n'est modifié.
/// Les montants sont TTC (la TVA des achats n'est pas récupérée tant que la société n'existe pas) ; aucun classement comptable.
/// </summary>
public static class RapportAchats
{
    public const int JoursMaximum = 400;

    public static string? VerifierPeriode(DateOnly du, DateOnly au)
    {
        if (au < du)
            return "La date de fin est avant la date de début.";
        if (au.DayNumber - du.DayNumber > JoursMaximum)
            return $"Choisissez une période de {JoursMaximum} jours au plus.";
        return null;
    }

    public static async Task<DonneesRapport> ChargerAsync(AounAutoDbContext db, DateOnly du, DateOnly au, DateTimeOffset maintenant, CancellationToken ct)
    {
        var debut = HeureTunisie.DebutJourUtc(du);
        var fin = HeureTunisie.DebutJourUtc(au.AddDays(1));

        var achats = await db.Achats.AsNoTracking().Include(a => a.Lignes).Where(a => a.Date >= du && a.Date <= au)
            .OrderBy(a => a.Date).ThenBy(a => a.CreeLe).ToListAsync(ct);
        var fournisseurs = await db.Fournisseurs.AsNoTracking().ToDictionaryAsync(f => f.Id, ct);
        var categories = await db.CategoriesProduit.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nom, ct);
        var employes = await db.Employes.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Nom, ct);
        var produits = await db.Produits.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var ids = achats.Select(a => a.Id).ToList();
        var pieces = await db.PiecesJointes.AsNoTracking().Where(p => ids.Contains(p.AchatId)).GroupBy(p => p.AchatId)
            .Select(g => new { g.Key, Nombre = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Nombre, ct);

        // Règlements faits dans la période (paiements fournisseurs et versements de remboursement, annulations comprises).
        var reglements = await db.Reglements.AsNoTracking().Where(r => r.Jour >= du && r.Jour <= au).OrderBy(r => r.Jour).ThenBy(r => r.FaitLe)
            .ToListAsync(ct);
        // Demandes envoyées dans la période.
        var demandes = await db.DemandesRemboursement.AsNoTracking()
            .Where(d => d.Statut != StatutRemboursement.Brouillon && d.SoumiseLe >= debut && d.SoumiseLe < fin).OrderBy(d => d.SoumiseLe).ToListAsync(ct);
        // Pour les achats de la période : leur demande la plus récente et ce qui a été payé au fournisseur (toutes dates).
        var demandesAchats = await db.DemandesRemboursement.AsNoTracking().Where(d => ids.Contains(d.AchatId)).ToListAsync(ct);
        var payesAchats = await db.Reglements.AsNoTracking().Where(r => ids.Contains(r.AchatId) && r.Type == TypeReglement.PaiementFournisseur)
            .GroupBy(r => r.AchatId).Select(g => new { g.Key, Total = g.Sum(r => r.Montant) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);

        var mouvements = await db.MouvementsStock.AsNoTracking().Where(m => m.Le >= debut && m.Le < fin).OrderBy(m => m.Le).ToListAsync(ct);
        var journal = await db.JournalFinancier.AsNoTracking().Where(e => e.Le >= debut && e.Le < fin).OrderBy(e => e.Le).ToListAsync(ct);

        var idsPassages = mouvements.Where(m => m.PassageId != null).Select(m => m.PassageId!.Value).Distinct().ToList();
        var services = await db.Services.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nom, ct);
        var passages = (await db.Passages.AsNoTracking().Where(p => idsPassages.Contains(p.Id))
                .Select(p => new { p.Id, p.Vehicule.Immatriculation, p.ServiceId, p.Travaux }).ToListAsync(ct))
            .ToDictionary(p => p.Id, p => (p.Immatriculation, p.ServiceId is { } s && services.TryGetValue(s, out var nom) ? nom : SansService));

        var noms = await AchatsEndpoints.NomsAsync(db,
            achats.Select(a => a.CreePar).Concat(reglements.Select(r => r.FaitPar)).Concat(mouvements.Select(m => m.FaitPar))
                .Concat(journal.Select(e => e.FaitPar)).Concat(demandes.Select(d => d.CreePar)), ct);

        var lignes = achats.Select(a =>
        {
            var f = a.FournisseurId is { } fid ? fournisseurs.GetValueOrDefault(fid) : null;
            decimal? reste = a.PayePar == PayePar.Garage && a.Statut != StatutAchat.Annule && !a.Paye
                ? a.TotalTtc - payesAchats.GetValueOrDefault(a.Id) : null;
            var demande = demandesAchats.Where(d => d.AchatId == a.Id).OrderByDescending(d => d.CreeLe).FirstOrDefault();
            return new AchatExport(a, f?.Nom, f?.MatriculeFiscal, categories.GetValueOrDefault(a.CategorieId, "?"),
                a.EmployeId is { } e ? employes.GetValueOrDefault(e) : null, noms.GetValueOrDefault(a.CreePar, "?"), pieces.GetValueOrDefault(a.Id),
                reste, demande);
        }).ToList();

        var tableau = await CalculerAsync(db, du, au, lignes, produits, reglements, demandes, mouvements, passages, ct);
        return new DonneesRapport
        {
            NomGarage = await db.Reglages.Select(r => r.Nom).SingleAsync(ct),
            Du = du, Au = au, GenereLe = maintenant, Achats = lignes, Produits = produits, Categories = categories, Reglements = reglements,
            Demandes = demandes, Mouvements = mouvements, Journal = journal, Noms = noms, Employes = employes, Passages = passages, Tableau = tableau,
        };
    }

    public const string SansService = "Sans service";

    private static async Task<TableauAchatsDto> CalculerAsync(AounAutoDbContext db, DateOnly du, DateOnly au, List<AchatExport> lignes,
        Dictionary<Guid, Produit> produits, List<Reglement> reglements, List<DemandeRemboursement> demandes, List<MouvementStock> mouvements,
        Dictionary<Guid, (string Plaque, string Service)> passages, CancellationToken ct)
    {
        var comptes = lignes.Where(l => l.Achat.Statut != StatutAchat.Annule).ToList();
        var aValider = comptes.Where(l => l.Achat.Statut == StatutAchat.AValider).ToList();

        static List<MontantParNomDto> Grouper(IEnumerable<AchatExport> source, Func<AchatExport, string> cle) => source.GroupBy(cle)
            .Select(g => new MontantParNomDto(g.Key, g.Sum(l => l.Achat.TotalTtc), g.Count())).OrderByDescending(x => x.Montant).ToList();

        var parFournisseur = Grouper(comptes, l => l.Fournisseur ?? "Sans fournisseur");
        if (parFournisseur.Count > 8)
        {
            var autres = parFournisseur.Skip(7).ToList();
            parFournisseur = [.. parFournisseur.Take(7), new MontantParNomDto("Autres fournisseurs", autres.Sum(x => x.Montant), autres.Sum(x => x.Nombre))];
        }

        // Factures à payer et reste à rembourser : ce qui est dû aujourd'hui, quelle que soit la date de l'achat.
        var nonPayes = await db.Achats.AsNoTracking().Where(a => a.PayePar == PayePar.Garage && !a.Paye && a.Statut != StatutAchat.Annule)
            .Select(a => new { a.Id, a.TotalTtc }).ToListAsync(ct);
        var idsNonPayes = nonPayes.Select(a => a.Id).ToList();
        var dejaPaye = await db.Reglements.AsNoTracking().Where(r => idsNonPayes.Contains(r.AchatId) && r.Type == TypeReglement.PaiementFournisseur)
            .SumAsync(r => (decimal?)r.Montant, ct) ?? 0m;
        var ouvertes = await db.DemandesRemboursement.AsNoTracking()
            .Where(d => d.Statut == StatutRemboursement.Soumise || d.Statut == StatutRemboursement.Approuvee
                || d.Statut == StatutRemboursement.PartiellementRemboursee)
            .Select(d => new { d.Statut, d.MontantApprouve, d.TotalVerse }).ToListAsync(ct);

        var approuvees = demandes.Where(d => d.MontantApprouve is not null && d.Statut != StatutRemboursement.Refusee).ToList();
        var remboursements = new RemboursementsPeriodeDto(demandes.Count, demandes.Sum(d => d.MontantDemande), approuvees.Sum(d => d.MontantApprouve!.Value),
            demandes.Count(d => d.Statut == StatutRemboursement.Refusee),
            reglements.Where(r => r.Type == TypeReglement.Remboursement).Sum(r => r.Montant),
            ouvertes.Count(d => d.Statut == StatutRemboursement.Soumise),
            ouvertes.Where(d => d.Statut != StatutRemboursement.Soumise).Sum(d => (d.MontantApprouve ?? 0) - d.TotalVerse));

        static decimal Valeur(MouvementStock m) => Arrondi.Dinars(m.Quantite * m.CoutUnitaire);
        var actifs = produits.Values.Where(p => p.Actif).ToList();
        var sorties = mouvements.Where(m => m.Type is TypeMouvement.SortieVoiture or TypeMouvement.ConsommationPrestation or TypeMouvement.AnnulationSortie)
            .ToList();
        var stock = new StockPeriodeDto(actifs.Sum(p => Arrondi.Dinars(p.Quantite * p.CoutMoyen)), actifs.Count,
            actifs.Count(p => p.SeuilMinimum is { } s && p.Quantite <= s),
            mouvements.Where(m => m.Type is TypeMouvement.Achat or TypeMouvement.AnnulationAchat).Sum(Valeur),
            -sorties.Sum(Valeur),
            mouvements.Where(m => m.Type == TypeMouvement.Correction).Sum(Valeur));

        var produitsConsommes = sorties.GroupBy(m => m.ProduitId).Select(g =>
            {
                var p = produits.GetValueOrDefault(g.Key);
                return new ProduitConsommeDto(p?.Nom ?? "?", p?.Unite ?? UniteProduit.Piece, -g.Sum(m => m.Quantite), -g.Sum(Valeur));
            })
            .Where(x => x.Quantite != 0).OrderByDescending(x => x.Cout).ToList();

        var parService = sorties.Where(m => m.PassageId != null).GroupBy(m => m.PassageId!.Value)
            .Select(g => new { Service = passages.TryGetValue(g.Key, out var p) ? p.Service : SansService, Cout = -g.Sum(Valeur), Net = g.Sum(m => m.Quantite) })
            .Where(x => x.Net != 0)
            .GroupBy(x => x.Service)
            .Select(g => new ConsommationServiceDto(g.Key, g.Count(), g.Sum(x => x.Cout), Arrondi.Dinars(g.Sum(x => x.Cout) / g.Count())))
            .OrderByDescending(x => x.Cout).ToList();

        var parMois = comptes.GroupBy(l => new DateOnly(l.Achat.Date.Year, l.Achat.Date.Month, 1)).OrderBy(g => g.Key)
            .Select(g => new MontantParNomDto(g.Key.ToString("yyyy-MM"), g.Sum(l => l.Achat.TotalTtc), g.Count())).ToList();

        return new TableauAchatsDto(du, au, comptes.Sum(l => l.Achat.TotalTtc), comptes.Sum(l => l.Achat.TotalHt), comptes.Sum(l => l.Achat.TotalTva),
            comptes.Sum(l => l.Achat.Timbre), comptes.Count, aValider.Count, aValider.Sum(l => l.Achat.TotalTtc),
            lignes.Count(l => l.Achat.Statut == StatutAchat.Annule), nonPayes.Sum(a => a.TotalTtc) - dejaPaye, nonPayes.Count,
            Grouper(comptes, l => l.Categorie), parFournisseur, Grouper(comptes, l => Libelles.Payeur(l.Achat.PayePar)),
            Grouper(comptes, l => Libelles.Mode(l.Achat.ModePaiement)), parMois, remboursements, stock, produitsConsommes, parService);
    }
}

/// <summary>Noms en français des valeurs, pour les exports.</summary>
public static class Libelles
{
    public static string Payeur(PayePar p) => p switch
    {
        PayePar.Garage => "Garage",
        PayePar.Proprietaire => "Propriétaire (de sa poche)",
        PayePar.Employe => "Employé (de sa poche)",
        _ => p.ToString(),
    };

    public static string Mode(ModePaiement m) => m switch
    {
        ModePaiement.EspecesCaisse => "Espèces de la caisse",
        ModePaiement.EspecesHorsCaisse => "Espèces hors caisse",
        ModePaiement.Carte => "Carte",
        ModePaiement.Virement => "Virement",
        ModePaiement.Cheque => "Chèque",
        _ => m.ToString(),
    };

    public static string Statut(StatutAchat s) => s switch
    {
        StatutAchat.AValider => "À valider",
        StatutAchat.Valide => "Validé",
        StatutAchat.Annule => "Annulé",
        _ => s.ToString(),
    };

    public static string Statut(StatutRemboursement s) => s switch
    {
        StatutRemboursement.Brouillon => "Brouillon",
        StatutRemboursement.Soumise => "À décider",
        StatutRemboursement.Approuvee => "Approuvée",
        StatutRemboursement.Refusee => "Refusée",
        StatutRemboursement.PartiellementRemboursee => "En partie remboursée",
        StatutRemboursement.Remboursee => "Remboursée",
        _ => s.ToString(),
    };

    public static string Reglement(TypeReglement t) => t == TypeReglement.PaiementFournisseur ? "Paiement fournisseur" : "Remboursement";

    public static string Unite(UniteProduit u) => u switch
    {
        UniteProduit.Piece => "pièce",
        UniteProduit.Litre => "L",
        UniteProduit.Kilogramme => "kg",
        UniteProduit.Metre => "m",
        _ => u.ToString(),
    };

    public static string Mouvement(TypeMouvement t) => t switch
    {
        TypeMouvement.Achat => "Achat",
        TypeMouvement.AnnulationAchat => "Annulation d'achat",
        TypeMouvement.Correction => "Correction",
        TypeMouvement.SortieVoiture => "Sortie vers une voiture",
        TypeMouvement.ConsommationPrestation => "Fiche de consommation",
        TypeMouvement.AnnulationSortie => "Annulation de sortie",
        _ => t.ToString(),
    };
}
