using AounAuto.Domain.Achats;
using AounAuto.Domain.RendezVous;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AounAuto.Api.Achats;

/// <summary>
/// Exports pour le comptable : un classeur Excel (toutes les lignes de la période) et un résumé PDF.
/// Montants en dinars (3 décimales), dates de Tunis. Aucun classement comptable : le comptable reprend les listes.
/// </summary>
public static class ExportsAchats
{
    private const string FormatDinars = "#,##0.000";
    private const string FormatQuantite = "#,##0.###";

    public static readonly string[] Avertissements =
    [
        "Montants TTC en dinars tunisiens. La TVA des achats n'est pas récupérée tant que la société n'est pas créée (coût du stock = TTC).",
        "Aucun classement comptable : les achats payés de sa poche par le propriétaire ou un employé sont listés à part avec leur remboursement.",
        "Les achats annulés restent dans la liste (statut « Annulé ») mais ne comptent pas dans les totaux.",
        "Traitement comptable et fiscal (TVA, timbre, retenue à la source, achats personnels) à faire valider par un comptable.",
    ];

    public static string NomFichier(DateOnly du, DateOnly au, string extension) => $"achats-{du:yyyy-MM-dd}-au-{au:yyyy-MM-dd}.{extension}";

    // ---------- Excel ----------

    public static byte[] Excel(DonneesRapport d)
    {
        using var classeur = new XLWorkbook();
        FeuilleResume(classeur, d);
        FeuilleAchats(classeur, d);
        FeuilleLignes(classeur, d);
        FeuilleReglements(classeur, d);
        FeuilleRemboursements(classeur, d);
        FeuilleStock(classeur, d);
        FeuilleMouvements(classeur, d);
        FeuilleJournal(classeur, d);
        using var flux = new MemoryStream();
        classeur.SaveAs(flux);
        return flux.ToArray();
    }

    private static void FeuilleResume(XLWorkbook classeur, DonneesRapport d)
    {
        var f = classeur.AddWorksheet("Résumé");
        var t = d.Tableau;
        f.Cell(1, 1).Value = $"{d.NomGarage} : achats et stock";
        f.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        f.Cell(2, 1).Value = $"Du {d.Du:dd/MM/yyyy} au {d.Au:dd/MM/yyyy}, généré le {HeureTunisie.De(d.GenereLe):dd/MM/yyyy HH:mm}";
        var ligne = 4;
        void Valeur(string libelle, decimal montant, string format = FormatDinars)
        {
            f.Cell(ligne, 1).Value = libelle;
            f.Cell(ligne, 2).Value = montant;
            f.Cell(ligne, 2).Style.NumberFormat.Format = format;
            ligne++;
        }
        void Titre(string texte)
        {
            ligne++;
            f.Cell(ligne, 1).Value = texte;
            f.Cell(ligne, 1).Style.Font.SetBold();
            ligne++;
        }
        Valeur("Total des achats TTC (hors annulés)", t.TotalTtc);
        Valeur("dont HT", t.TotalHt);
        Valeur("dont TVA", t.TotalTva);
        Valeur("dont timbres", t.Timbres);
        Valeur("Nombre d'achats", t.NombreAchats, "0");
        Valeur("Achats à valider (montant)", t.MontantAValider);
        Valeur("Factures à payer aujourd'hui (reste)", t.FacturesAPayer);
        Titre("Payé par");
        foreach (var x in t.ParPayeur) Valeur(x.Nom, x.Montant);
        Titre("Par catégorie");
        foreach (var x in t.ParCategorie) Valeur(x.Nom, x.Montant);
        Titre("Par fournisseur");
        foreach (var x in t.ParFournisseur) Valeur(x.Nom, x.Montant);
        Titre("Par mode de paiement");
        foreach (var x in t.ParMode) Valeur(x.Nom, x.Montant);
        Titre("Remboursements");
        Valeur("Demandes envoyées (montant)", t.Remboursements.MontantDemande);
        Valeur("Montant approuvé", t.Remboursements.MontantApprouve);
        Valeur("Versé dans la période", t.Remboursements.Verse);
        Valeur("Reste à rembourser aujourd'hui", t.Remboursements.ResteARembourser);
        Titre("Stock");
        Valeur("Valeur du stock aujourd'hui (coût moyen TTC)", t.Stock.ValeurActuelle);
        Valeur("Entrées par achats", t.Stock.Entrees);
        Valeur("Sorties vers les voitures", t.Stock.SortiesVoitures);
        Valeur("Corrections après comptage", t.Stock.Corrections);
        Titre("À lire");
        foreach (var a in Avertissements)
        {
            f.Cell(ligne, 1).Value = a;
            ligne++;
        }
        f.Column(1).Width = 60;
        f.Column(2).Width = 18;
    }

    /// <summary>Écrit un tableau (en-têtes + lignes), avec filtre et volet figé.</summary>
    private static IXLWorksheet Tableau<T>(XLWorkbook classeur, string nom, IReadOnlyList<T> lignes, params (string Titre, Func<T, object?> Valeur, string? Format)[] colonnes)
    {
        var f = classeur.AddWorksheet(nom);
        for (var c = 0; c < colonnes.Length; c++)
        {
            f.Cell(1, c + 1).Value = colonnes[c].Titre;
            f.Cell(1, c + 1).Style.Font.SetBold();
        }
        for (var l = 0; l < lignes.Count; l++)
        {
            for (var c = 0; c < colonnes.Length; c++)
            {
                var cellule = f.Cell(l + 2, c + 1);
                cellule.Value = colonnes[c].Valeur(lignes[l]) switch
                {
                    null => Blank.Value,
                    decimal m => m,
                    int n => n,
                    DateOnly j => j.ToDateTime(TimeOnly.MinValue),
                    DateTimeOffset i => HeureTunisie.De(i).DateTime,
                    bool b => b ? "oui" : "non",
                    var v => v.ToString(),
                };
                if (colonnes[c].Format is { } format)
                    cellule.Style.NumberFormat.Format = format;
            }
        }
        if (lignes.Count > 0)
            f.Range(1, 1, lignes.Count + 1, colonnes.Length).SetAutoFilter();
        f.SheetView.FreezeRows(1);
        f.Columns(1, colonnes.Length).AdjustToContents(1, Math.Min(lignes.Count + 1, 300), 8, 50);
        return f;
    }

    private const string Jour = "dd/mm/yyyy";
    private const string Instant = "dd/mm/yyyy hh:mm";

    private static void FeuilleAchats(XLWorkbook classeur, DonneesRapport d) => Tableau(classeur, "Achats", d.Achats,
        ("Date", a => a.Achat.Date, Jour),
        ("Fournisseur", a => a.Fournisseur, null),
        ("Matricule fiscal", a => a.MatriculeFournisseur, null),
        ("N° facture", a => a.Achat.NumeroFacture, null),
        ("Catégorie", a => a.Categorie, null),
        ("Total HT", a => a.Achat.TotalHt, FormatDinars),
        ("TVA", a => a.Achat.TotalTva, FormatDinars),
        ("Timbre", a => a.Achat.Timbre, FormatDinars),
        ("Total TTC", a => a.Achat.TotalTtc, FormatDinars),
        ("Total imprimé", a => a.Achat.TotalFacture, FormatDinars),
        ("Payé par", a => Libelles.Payeur(a.Achat.PayePar), null),
        ("Employé", a => a.Employe, null),
        ("Mode", a => Libelles.Mode(a.Achat.ModePaiement), null),
        ("Payé", a => a.Achat.Paye, null),
        ("Reste à payer", a => a.ResteAPayer, FormatDinars),
        ("Remboursement", a => a.Demande is { } x ? Libelles.Statut(x.Statut) : null, null),
        ("Remboursé", a => a.Demande?.TotalVerse, FormatDinars),
        ("Statut", a => Libelles.Statut(a.Achat.Statut), null),
        ("Motif d'annulation", a => a.Achat.MotifAnnulation, null),
        ("Justificatifs", a => a.Justificatifs, "0"),
        ("Saisi par", a => a.SaisiPar, null),
        ("Note", a => a.Achat.Note, null));

    private static void FeuilleLignes(XLWorkbook classeur, DonneesRapport d)
    {
        var lignes = d.Achats.SelectMany(a => a.Achat.Lignes.OrderBy(l => l.Ordre).Select(l => (a, l))).ToList();
        Tableau(classeur, "Lignes", lignes,
            ("Date", x => x.a.Achat.Date, Jour),
            ("Fournisseur", x => x.a.Fournisseur, null),
            ("N° facture", x => x.a.Achat.NumeroFacture, null),
            ("Libellé", x => x.l.Libelle, null),
            ("Produit en stock", x => x.l.ProduitId is { } p && d.Produits.TryGetValue(p, out var pr) ? pr.Nom : null, null),
            ("Quantité", x => x.l.Quantite, FormatQuantite),
            ("Prix unitaire HT", x => x.l.PrixUnitaireHt, FormatDinars),
            ("Remise", x => x.l.Remise, FormatDinars),
            ("Taux TVA %", x => x.l.TauxTva, "0"),
            ("Total HT", x => x.l.TotalHt, FormatDinars),
            ("TVA", x => x.l.TotalTva, FormatDinars),
            ("Total TTC", x => x.l.TotalTtc, FormatDinars),
            ("Statut de l'achat", x => Libelles.Statut(x.a.Achat.Statut), null));
    }

    private static void FeuilleReglements(XLWorkbook classeur, DonneesRapport d)
    {
        var achats = d.Achats.ToDictionary(a => a.Achat.Id);
        Tableau(classeur, "Règlements", d.Reglements,
            ("Jour", r => r.Jour, Jour),
            ("Type", r => Libelles.Reglement(r.Type), null),
            ("Montant", r => r.Montant, FormatDinars),
            ("Mode", r => Libelles.Mode(r.Mode), null),
            ("Annulation", r => r.EstAnnulation, null),
            ("Annulé", r => r.Annule, null),
            ("Achat du", r => achats.TryGetValue(r.AchatId, out var a) ? a.Achat.Date : null, Jour),
            ("Fournisseur", r => achats.TryGetValue(r.AchatId, out var a) ? a.Fournisseur : null, null),
            ("Note", r => r.Note, null),
            ("Fait par", r => d.Noms.GetValueOrDefault(r.FaitPar, "?"), null),
            ("Le", r => r.FaitLe, Instant));
    }

    private static string Beneficiaire(DonneesRapport d, DemandeRemboursement x) => x.Beneficiaire == PayePar.Employe
        ? x.EmployeId is { } e ? d.Employes.GetValueOrDefault(e, "Employé") : "Employé"
        : "Propriétaire";

    private static void FeuilleRemboursements(XLWorkbook classeur, DonneesRapport d) => Tableau(classeur, "Remboursements", d.Demandes,
        ("Envoyée le", x => x.SoumiseLe, Instant),
        ("Bénéficiaire", x => Beneficiaire(d, x), null),
        ("Demandé", x => x.MontantDemande, FormatDinars),
        ("Approuvé", x => x.MontantApprouve, FormatDinars),
        ("Versé", x => x.TotalVerse, FormatDinars),
        ("Reste", x => x.Reste, FormatDinars),
        ("Statut", x => Libelles.Statut(x.Statut), null),
        ("Auto-approuvé", x => x.AutoApprouvee, null),
        ("Motif du refus", x => x.MotifRefus, null),
        ("Note", x => x.Note, null));

    private static void FeuilleStock(XLWorkbook classeur, DonneesRapport d)
    {
        var produits = d.Produits.Values.Where(p => p.Actif).OrderBy(p => d.Categories.GetValueOrDefault(p.CategorieId)).ThenBy(p => p.Nom).ToList();
        Tableau(classeur, "Stock (aujourd'hui)", produits,
            ("Produit", p => p.Nom, null),
            ("Catégorie", p => d.Categories.GetValueOrDefault(p.CategorieId, "?"), null),
            ("Marque", p => p.Marque, null),
            ("Référence", p => p.Reference, null),
            ("Quantité", p => p.Quantite, FormatQuantite),
            ("Unité", p => Libelles.Unite(p.Unite), null),
            ("Coût moyen TTC", p => p.CoutMoyen, FormatDinars),
            ("Valeur", p => Arrondi.Dinars(p.Quantite * p.CoutMoyen), FormatDinars),
            ("Seuil", p => p.SeuilMinimum, FormatQuantite),
            ("Sous le seuil", p => p.SeuilMinimum is { } s && p.Quantite <= s, null),
            ("Emplacement", p => p.Emplacement, null));
    }

    private static void FeuilleMouvements(XLWorkbook classeur, DonneesRapport d) => Tableau(classeur, "Mouvements de stock", d.Mouvements,
        ("Le", m => m.Le, Instant),
        ("Produit", m => d.Produits.TryGetValue(m.ProduitId, out var p) ? p.Nom : "?", null),
        ("Type", m => Libelles.Mouvement(m.Type), null),
        ("Quantité", m => m.Quantite, FormatQuantite),
        ("Unité", m => d.Produits.TryGetValue(m.ProduitId, out var p) ? Libelles.Unite(p.Unite) : null, null),
        ("Coût unitaire", m => m.CoutUnitaire, FormatDinars),
        ("Valeur", m => Arrondi.Dinars(m.Quantite * m.CoutUnitaire), FormatDinars),
        ("Stock après", m => m.QuantiteApres, FormatQuantite),
        ("Voiture", m => m.PassageId is { } id && d.Passages.TryGetValue(id, out var v) ? v.Plaque : null, null),
        ("Service", m => m.PassageId is { } id && d.Passages.TryGetValue(id, out var v) ? v.Service : null, null),
        ("Motif", m => m.Motif, null),
        ("Fait par", m => d.Noms.GetValueOrDefault(m.FaitPar, "?"), null));

    private static void FeuilleJournal(XLWorkbook classeur, DonneesRapport d) => Tableau(classeur, "Journal", d.Journal,
        ("Le", e => e.Le, Instant),
        ("Objet", e => e.Objet, null),
        ("Action", e => e.Action, null),
        ("Détails", e => e.Details, null),
        ("Motif", e => e.Motif, null),
        ("Fait par", e => d.Noms.GetValueOrDefault(e.FaitPar, "?"), null));

    // ---------- PDF ----------

    /// <summary>Format français écrit à la main : l'appli tourne en mode « globalisation invariante » (pas de culture fr-FR).</summary>
    private static readonly System.Globalization.NumberFormatInfo Francais = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "\u202F" };

    private static string Dt(decimal m) => m.ToString("#,##0.000", Francais) + " DT";

    public static byte[] Pdf(DonneesRapport d)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var t = d.Tableau;
        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(s => s.FontSize(9.5f).FontColor("#0F172A"));
            page.Header().Column(c =>
            {
                c.Item().Text($"{d.NomGarage} : achats et stock").FontSize(16).Bold();
                c.Item().Text($"Du {d.Du:dd/MM/yyyy} au {d.Au:dd/MM/yyyy}, généré le {HeureTunisie.De(d.GenereLe):dd/MM/yyyy HH:mm}").FontColor("#475569");
                c.Item().PaddingTop(6).LineHorizontal(1).LineColor("#CBD5E1");
            });
            page.Content().PaddingTop(10).Column(c =>
            {
                c.Spacing(12);
                c.Item().Row(r =>
                {
                    r.Spacing(8);
                    Chiffre(r.RelativeItem(), "Achats TTC", Dt(t.TotalTtc), $"{t.NombreAchats} achat(s)");
                    Chiffre(r.RelativeItem(), "Factures à payer", Dt(t.FacturesAPayer), $"{t.NombreFacturesAPayer} facture(s)");
                    Chiffre(r.RelativeItem(), "Reste à rembourser", Dt(t.Remboursements.ResteARembourser), $"{t.Remboursements.EnAttenteDecision} à décider");
                    Chiffre(r.RelativeItem(), "Valeur du stock", Dt(t.Stock.ValeurActuelle), $"{t.Stock.SousLeSeuil} sous le seuil");
                });
                c.Item().Row(r =>
                {
                    r.Spacing(12);
                    r.RelativeItem().Element(e => Repartition(e, "Par catégorie", t.ParCategorie));
                    r.RelativeItem().Element(e => Repartition(e, "Payé par", t.ParPayeur));
                });
                c.Item().Row(r =>
                {
                    r.Spacing(12);
                    r.RelativeItem().Element(e => Repartition(e, "Par fournisseur", t.ParFournisseur));
                    r.RelativeItem().Element(e => Repartition(e, "Par mode de paiement", t.ParMode));
                });
                if (t.ConsommationParService.Count > 0)
                    c.Item().Element(e => Repartition(e, "Produits sortis par service (coût)",
                        t.ConsommationParService.Select(s => new MontantParNomDto($"{s.Service} ({s.Voitures} voiture(s), {Dt(s.CoutMoyen)} par voiture)", s.Cout, s.Voitures)).ToList()));

                c.Item().Text("Liste des achats").FontSize(12).Bold();
                c.Item().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(54);
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(2);
                        cols.ConstantColumn(70);
                    });
                    table.Header(h =>
                    {
                        foreach (var titre in new[] { "Date", "Fournisseur", "N° facture", "Payé par", "Statut", "TTC" })
                            h.Cell().BorderBottom(1).BorderColor("#94A3B8").PaddingVertical(3).Text(titre).Bold();
                    });
                    foreach (var a in d.Achats)
                    {
                        var annule = a.Achat.Statut == StatutAchat.Annule;
                        IContainer Cellule(IContainer x) => x.BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(2);
                        table.Cell().Element(Cellule).Text(a.Achat.Date.ToString("dd/MM/yy"));
                        table.Cell().Element(Cellule).Text(a.Fournisseur ?? "Sans fournisseur");
                        table.Cell().Element(Cellule).Text(a.Achat.NumeroFacture ?? "");
                        table.Cell().Element(Cellule).Text(Libelles.Payeur(a.Achat.PayePar));
                        table.Cell().Element(Cellule).Text(Libelles.Statut(a.Achat.Statut));
                        var montant = table.Cell().Element(Cellule).AlignRight().Text(Dt(a.Achat.TotalTtc));
                        if (annule) montant.Strikethrough().FontColor("#94A3B8");
                    }
                });
                c.Item().PaddingTop(6).Column(av =>
                {
                    av.Item().Text("À lire").Bold();
                    foreach (var a in Avertissements)
                        av.Item().Text("• " + a).FontColor("#475569");
                });
            });
            page.Footer().AlignRight().Text(x =>
            {
                x.Span("Page ");
                x.CurrentPageNumber();
                x.Span(" sur ");
                x.TotalPages();
            });
        })).GeneratePdf();
    }

    private static void Chiffre(IContainer e, string titre, string valeur, string detail) =>
        e.Border(1).BorderColor("#E2E8F0").Padding(8).Column(c =>
        {
            c.Item().Text(titre).FontColor("#475569");
            c.Item().Text(valeur).FontSize(12).Bold();
            c.Item().Text(detail).FontSize(8).FontColor("#64748B");
        });

    private static void Repartition(IContainer e, string titre, List<MontantParNomDto> lignes) => e.Column(c =>
    {
        c.Item().Text(titre).Bold();
        if (lignes.Count == 0)
        {
            c.Item().Text("Rien sur la période.").FontColor("#64748B");
            return;
        }
        foreach (var l in lignes)
            c.Item().BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(2).Row(r =>
            {
                r.RelativeItem().Text(l.Nom);
                r.ConstantItem(80).AlignRight().Text(Dt(l.Montant));
            });
    });
}
