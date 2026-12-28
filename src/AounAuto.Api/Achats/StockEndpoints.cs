using AounAuto.Api.Comptes;
using System.Security.Claims;
using AounAuto.Api.Caisse;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record SaisieFournisseur(string? Nom, string? MatriculeFiscal = null, string? Telephone = null, string? Adresse = null,
    string? Note = null, bool Actif = true);

public sealed record FournisseurDto(Guid Id, string Nom, string? MatriculeFiscal, string? Telephone, string? Adresse, string? Note, bool Actif,
    int NombreAchats, decimal TotalAchats, decimal AchatsAPayer);

public sealed record SaisieProduit(string? Nom, int CategorieId, string? Marque, string? Reference, string? Compatibilite, UniteProduit Unite,
    decimal? PrixVente, decimal? SeuilMinimum, Guid? FournisseurId, string? Emplacement, bool Actif = true);

public sealed record ProduitDto(Guid Id, string Nom, int CategorieId, string Categorie, string? Marque, string? Reference, string? Compatibilite,
    UniteProduit Unite, decimal Quantite, decimal CoutMoyen, decimal Valeur, decimal? PrixVente, decimal? SeuilMinimum, bool SousLeSeuil,
    Guid? FournisseurId, string? Fournisseur, string? Emplacement, bool Actif);

public sealed record MouvementDto(Guid Id, TypeMouvement Type, decimal Quantite, decimal CoutUnitaire, decimal QuantiteApres, Guid? AchatId,
    string? Motif, string FaitPar, DateTimeOffset Le);

public sealed record FicheProduitDto(ProduitDto Produit, List<MouvementDto> Mouvements);

public sealed record StockDto(List<ProduitDto> Produits, decimal ValeurTotale, int SousLeSeuil, bool VoitLesCouts);

public sealed record SaisieCorrection(decimal QuantiteComptee, string? Motif);

public sealed record SaisieCategorie(string? Nom, ColonneDepense ColonneCaisse, bool Active = true);

/// <summary>Stock (produits, mouvements, corrections), fournisseurs et catégories.</summary>
public static class StockEndpoints
{
    public static IEndpointRouteBuilder MapStock(this IEndpointRouteBuilder app)
    {
        var voir = app.MapGroup("/api/stock").RequireAuthorization(AccesModuleHandler.Politique(Modules.Stock)).WithTags("Stock");

        voir.MapGet("", async (AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var produits = await ProduitsAsync(db, null, ct);
            var couts = await droits.AAsync(moi, Modules.AchatsTous);
            return Results.Ok(new StockDto(couts ? produits : produits.Select(SansCouts).ToList(),
                couts ? produits.Where(p => p.Actif).Sum(p => p.Valeur) : 0m, produits.Count(p => p.Actif && p.SousLeSeuil), couts));
        });

        voir.MapGet("/produits/{id:guid}", async (Guid id, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var produit = (await ProduitsAsync(db, id, ct)).SingleOrDefault();
            if (produit is null)
                return Results.NotFound();
            var couts = await droits.AAsync(moi, Modules.AchatsTous);
            var mouvements = await db.MouvementsStock.AsNoTracking().Where(m => m.ProduitId == id).OrderByDescending(m => m.Le).Take(200).ToListAsync(ct);
            var noms = await AchatsEndpoints.NomsAsync(db, mouvements.Select(m => m.FaitPar), ct);
            return Results.Ok(new FicheProduitDto(couts ? produit : SansCouts(produit), mouvements.Select(m => new MouvementDto(m.Id, m.Type, m.Quantite,
                couts ? m.CoutUnitaire : 0m, m.QuantiteApres, m.AchatId, m.Motif, noms.GetValueOrDefault(m.FaitPar, "?"), m.Le)).ToList()));
        });

        voir.MapGet("/categories", async (AounAutoDbContext db, CancellationToken ct) => Results.Ok(await db.CategoriesProduit.AsNoTracking()
            .OrderBy(c => c.Ordre).Select(c => new CategorieDto(c.Id, c.Nom, c.ColonneCaisse, c.Active)).ToListAsync(ct)));

        var gerer = app.MapGroup("/api/stock").RequireAuthorization(AccesModuleHandler.Politique(Modules.ProduitsFournisseurs)).WithTags("Stock");

        gerer.MapPost("/produits", async (SaisieProduit s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
            await CreerProduitAsync(s, db, horloge, ct));

        gerer.MapPut("/produits/{id:guid}", async (Guid id, SaisieProduit s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var produit = await db.Produits.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (produit is null)
                return Results.NotFound();
            if (await VerifierProduitAsync(s, db, ct) is { } refus)
                return refus;
            try
            {
                produit.Modifier(s.Nom, s.CategorieId, s.Marque, s.Reference, s.Compatibilite, s.Unite, s.PrixVente, s.SeuilMinimum, s.FournisseurId,
                    s.Emplacement, s.Actif);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        gerer.MapGet("/fournisseurs", async (AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var couts = await droits.AAsync(moi, Modules.AchatsTous);
            var totaux = await db.Achats.AsNoTracking().Where(a => a.Statut != StatutAchat.Annule && a.FournisseurId != null)
                .GroupBy(a => a.FournisseurId!.Value)
                .Select(g => new { g.Key, Nombre = g.Count(), Total = g.Sum(a => a.TotalTtc), APayer = g.Where(a => !a.Paye).Sum(a => a.TotalTtc) })
                .ToDictionaryAsync(x => x.Key, ct);
            // Paiements déjà versés sur des factures pas encore soldées (une annulation est un règlement négatif).
            var verses = await (from r in db.Reglements.AsNoTracking()
                                join a in db.Achats on r.AchatId equals a.Id
                                where r.Type == TypeReglement.PaiementFournisseur && !a.Paye && a.Statut != StatutAchat.Annule && a.FournisseurId != null
                                group r by a.FournisseurId!.Value into g
                                select new { g.Key, Total = g.Sum(r => r.Montant) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
            var fournisseurs = await db.Fournisseurs.AsNoTracking().OrderBy(f => f.Nom).ToListAsync(ct);
            return Results.Ok(fournisseurs.Select(f =>
            {
                var t = totaux.GetValueOrDefault(f.Id);
                return new FournisseurDto(f.Id, f.Nom, f.MatriculeFiscal, f.Telephone, f.Adresse, f.Note, f.Actif, t?.Nombre ?? 0,
                    couts ? t?.Total ?? 0 : 0, couts ? (t?.APayer ?? 0) - verses.GetValueOrDefault(f.Id) : 0);
            }).ToList());
        });

        gerer.MapPost("/fournisseurs", async (SaisieFournisseur s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
            await CreerFournisseurAsync(s, db, horloge, ct));

        gerer.MapPut("/fournisseurs/{id:guid}", async (Guid id, SaisieFournisseur s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var fournisseur = await db.Fournisseurs.SingleOrDefaultAsync(f => f.Id == id, ct);
            if (fournisseur is null)
                return Results.NotFound();
            try
            {
                fournisseur.Modifier(s.Nom, s.MatriculeFiscal, s.Telephone, s.Adresse, s.Note, s.Actif);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        app.MapPost("/api/stock/produits/{id:guid}/correction", async (Guid id, SaisieCorrection s, AounAutoDbContext db, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var produit = await db.Produits.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (produit is null)
                return Results.NotFound();
            if (s.QuantiteComptee < 0)
                return Results.BadRequest(new { erreur = "La quantité comptée ne peut pas être négative." });
            var ecart = Arrondi.Quantite(s.QuantiteComptee) - produit.Quantite;
            if (ecart == 0)
                return Results.BadRequest(new { erreur = "La quantité comptée est déjà celle du stock : rien à corriger." });
            try
            {
                db.MouvementsStock.Add(MouvementStock.Appliquer(produit, TypeMouvement.Correction, ecart, produit.CoutMoyen, null, null, s.Motif,
                    CaisseEndpoints.IdDe(moi), horloge.GetUtcNow()));
                JournalFinancier.Ecrire(db, "Stock", produit.Id, null, "Correction", new { Ecart = ecart, produit.Quantite, produit.CoutMoyen },
                    s.Motif, CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
                await db.SaveChangesAsync(ct);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { erreur = "Le stock vient de changer : recomptez et réessayez." });
            }
            return Results.NoContent();
        }).RequireAuthorization(AccesModuleHandler.Politique(Modules.StockCorriger)).WithTags("Stock");

        var admin = app.MapGroup("/api/stock/categories").RequireAuthorization("Admin").WithTags("Stock");

        admin.MapPost("", async (SaisieCategorie s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (VerifierCategorie(s) is { } refus)
                return refus;
            var ordre = (await db.CategoriesProduit.MaxAsync(c => (int?)c.Ordre, ct) ?? 0) + 1;
            var categorie = new CategorieProduit { Nom = s.Nom!.Trim(), ColonneCaisse = s.ColonneCaisse, Ordre = ordre, Active = s.Active };
            db.CategoriesProduit.Add(categorie);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/stock/categories/{categorie.Id}", new { categorie.Id });
        });

        admin.MapPut("/{id:int}", async (int id, SaisieCategorie s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var categorie = await db.CategoriesProduit.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (categorie is null)
                return Results.NotFound();
            if (VerifierCategorie(s) is { } refus)
                return refus;
            categorie.Nom = s.Nom!.Trim();
            categorie.ColonneCaisse = s.ColonneCaisse;
            categorie.Active = s.Active;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    internal static async Task<IResult> CreerProduitAsync(SaisieProduit s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        if (await VerifierProduitAsync(s, db, ct) is { } refus)
            return refus;
        Produit produit;
        try
        {
            produit = Produit.Creer(s.Nom, s.CategorieId, s.Unite, horloge.GetUtcNow());
            produit.Modifier(s.Nom, s.CategorieId, s.Marque, s.Reference, s.Compatibilite, s.Unite, s.PrixVente, s.SeuilMinimum, s.FournisseurId,
                s.Emplacement, s.Actif);
        }
        catch (ArgumentException e)
        {
            return Results.BadRequest(new { erreur = e.Message });
        }
        db.Produits.Add(produit);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/stock/produits/{produit.Id}", new { produit.Id });
    }

    internal static async Task<IResult> CreerFournisseurAsync(SaisieFournisseur s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        Fournisseur fournisseur;
        try
        {
            fournisseur = Fournisseur.Creer(s.Nom, s.MatriculeFiscal, s.Telephone, s.Adresse, s.Note, horloge.GetUtcNow());
        }
        catch (ArgumentException e)
        {
            return Results.BadRequest(new { erreur = e.Message });
        }
        if (await db.Fournisseurs.AnyAsync(f => f.Nom.ToLower() == fournisseur.Nom.ToLower(), ct))
            return Results.Conflict(new { erreur = $"Le fournisseur « {fournisseur.Nom} » existe déjà." });
        db.Fournisseurs.Add(fournisseur);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/stock/fournisseurs/{fournisseur.Id}", new { fournisseur.Id });
    }

    private static async Task<IResult?> VerifierProduitAsync(SaisieProduit s, AounAutoDbContext db, CancellationToken ct)
    {
        if (!await db.CategoriesProduit.AnyAsync(c => c.Id == s.CategorieId, ct))
            return Results.BadRequest(new { erreur = "Choisissez la catégorie du produit." });
        if (s.FournisseurId is { } f && !await db.Fournisseurs.AnyAsync(x => x.Id == f, ct))
            return Results.BadRequest(new { erreur = "Ce fournisseur n'existe pas." });
        return null;
    }

    private static IResult? VerifierCategorie(SaisieCategorie s)
    {
        if (string.IsNullOrWhiteSpace(s.Nom) || s.Nom.Trim().Length > CategorieProduit.NomMaximum)
            return Results.BadRequest(new { erreur = $"Le nom de la catégorie fait de 1 à {CategorieProduit.NomMaximum} caractères." });
        return Enum.IsDefined(s.ColonneCaisse) ? null : Results.BadRequest(new { erreur = "Colonne de caisse inconnue." });
    }

    private static async Task<List<ProduitDto>> ProduitsAsync(AounAutoDbContext db, Guid? id, CancellationToken ct)
    {
        var requete = db.Produits.AsNoTracking();
        if (id is { } i)
            requete = requete.Where(p => p.Id == i);
        var produits = await requete.OrderBy(p => p.Nom).ToListAsync(ct);
        var categories = await db.CategoriesProduit.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nom, ct);
        var fournisseurs = await db.Fournisseurs.AsNoTracking().ToDictionaryAsync(f => f.Id, f => f.Nom, ct);
        return produits.Select(p => new ProduitDto(p.Id, p.Nom, p.CategorieId, categories.GetValueOrDefault(p.CategorieId, "?"), p.Marque, p.Reference,
            p.Compatibilite, p.Unite, p.Quantite, p.CoutMoyen, p.Valeur, p.PrixVente, p.SeuilMinimum, p.SousLeSeuil, p.FournisseurId,
            p.FournisseurId is { } f ? fournisseurs.GetValueOrDefault(f) : null, p.Emplacement, p.Actif)).ToList();
    }

    /// <summary>Sans le droit « voir tous les achats », les prix d'achat et la valeur du stock restent cachés.</summary>
    private static ProduitDto SansCouts(ProduitDto p) => p with { CoutMoyen = 0, Valeur = 0 };
}
