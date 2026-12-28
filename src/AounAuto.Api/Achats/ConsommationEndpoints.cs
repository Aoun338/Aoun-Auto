using System.Security.Claims;
using AounAuto.Api.Caisse;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record SaisieConsommation(int ServiceId, Guid ProduitId, int? CategorieVehiculeId, decimal QuantiteParVoiture, string? Note);
public sealed record ModificationConsommation(decimal QuantiteParVoiture, string? Note);
public sealed record SaisieAutomatique(bool Active);
public sealed record LigneSortie(Guid ProduitId, decimal Quantite);
public sealed record SaisieSorties(List<LigneSortie>? Lignes, string? Motif);

public sealed record LigneFicheDto(Guid Id, Guid ProduitId, string Produit, UniteProduit Unite, int? CategorieVehiculeId, string? CategorieVehicule,
    decimal QuantiteParVoiture, decimal VoituresParUnite, decimal? CoutParVoiture, string? Note);

public sealed record ServiceFicheDto(int ServiceId, string Service, List<LigneFicheDto> Lignes);
public sealed record ChoixProduitDto(Guid Id, string Nom, UniteProduit Unite, decimal Quantite);
public sealed record ChoixCategorieDto(int Id, string Nom);

public sealed record FichesDto(List<ServiceFicheDto> Services, List<ChoixProduitDto> Produits, List<ChoixCategorieDto> Categories, bool Automatique,
    bool PeutModifier, bool VoitLesCouts);

public sealed record SortieDto(Guid Id, Guid ProduitId, string Produit, UniteProduit Unite, decimal Quantite, decimal? Cout, TypeMouvement Type,
    string? Motif, string FaitPar, DateTimeOffset Le, bool Annulee);

public sealed record PropositionDto(Guid ProduitId, string Produit, UniteProduit Unite, decimal Quantite, decimal Disponible);

public sealed record VoitureStockDto(Guid PassageId, string Immatriculation, string? Modele, string Travaux, string? Service, EtapePassage Etape,
    decimal? MontantTtc, List<SortieDto> Sorties, decimal? CoutProduits, decimal? Marge, List<PropositionDto> Fiche, bool FicheAppliquee,
    List<ChoixProduitDto> Produits, bool VoitLesCouts);

/// <summary>Sortie des produits d'une fiche de consommation pour une voiture (automatique à « prête », ou à la demande).</summary>
public sealed class ServiceConsommation(AounAutoDbContext db)
{
    /// <summary>
    /// Ajoute (sans sauvegarder) les sorties de la fiche du service de la voiture. Jamais deux fois pour la même voiture ;
    /// un produit en rupture ne sort que ce qui reste, et la sortie le dit. Renvoie le nombre de produits sortis.
    /// </summary>
    public async Task<int> AppliquerAsync(Guid passageId, Guid par, DateTimeOffset le, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().Where(p => p.Id == passageId)
            .Select(p => new { p.ServiceId, p.Vehicule.CategorieVehiculeId, p.Vehicule.Immatriculation }).SingleOrDefaultAsync(ct);
        if (passage?.ServiceId is not { } serviceId)
            return 0;
        if (await db.MouvementsStock.AnyAsync(m => m.PassageId == passageId && m.Type == TypeMouvement.ConsommationPrestation, ct))
            return 0;
        var lignes = ConsommationService.PourVoiture(
            await db.ConsommationsService.AsNoTracking().Where(c => c.ServiceId == serviceId).ToListAsync(ct), passage.CategorieVehiculeId);
        if (lignes.Count == 0)
            return 0;
        var ids = lignes.Select(l => l.ProduitId).ToList();
        var produits = await db.Produits.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var sortis = 0;
        foreach (var l in lignes)
        {
            if (!produits.TryGetValue(l.ProduitId, out var produit) || !produit.Actif || produit.Quantite <= 0)
                continue;
            var quantite = Math.Min(l.QuantiteParVoiture, produit.Quantite);
            var motif = quantite < l.QuantiteParVoiture
                ? $"Fiche de consommation : stock insuffisant, {quantite:0.###} sorti sur {l.QuantiteParVoiture:0.###}"
                : "Fiche de consommation";
            db.MouvementsStock.Add(MouvementStock.Appliquer(produit, TypeMouvement.ConsommationPrestation, -quantite, 0, null, null, motif, par, le,
                passageId));
            sortis++;
        }
        if (sortis > 0)
            JournalFinancier.Ecrire(db, "Stock", passageId, null, "Consommation de la fiche", new { passage.Immatriculation, Produits = sortis },
                null, par, le);
        return sortis;
    }
}

/// <summary>Fiches de consommation par service et sorties de stock vers les voitures de l'atelier (coût des produits, marge).</summary>
public static class ConsommationEndpoints
{
    public static IEndpointRouteBuilder MapConsommation(this IEndpointRouteBuilder app)
    {
        // Fiches de consommation : visibles avec le stock, modifiables avec « produits et fournisseurs ».
        app.MapGet("/api/stock/consommations", async (AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var couts = await droits.AAsync(moi, Modules.AchatsTous);
            var proposees = (await db.ModulesGarageAsync(ct)).Categories;
            var services = await db.Services.AsNoTracking().Where(s => s.Actif && proposees.Contains(s.Categorie)).OrderBy(s => s.Categorie).ThenBy(s => s.Ordre)
                .Select(s => new { s.Id, s.Nom }).ToListAsync(ct);
            var lignes = await db.ConsommationsService.AsNoTracking().ToListAsync(ct);
            var produits = await db.Produits.AsNoTracking().OrderBy(p => p.Nom).ToListAsync(ct);
            var parId = produits.ToDictionary(p => p.Id);
            var categories = await db.CategoriesVehicule.AsNoTracking().OrderBy(c => c.Ordre).Select(c => new ChoixCategorieDto(c.Id, c.Nom))
                .ToListAsync(ct);
            var nomsCategories = categories.ToDictionary(c => c.Id, c => c.Nom);
            return Results.Ok(new FichesDto(
                services.Select(s => new ServiceFicheDto(s.Id, s.Nom, lignes.Where(l => l.ServiceId == s.Id && parId.ContainsKey(l.ProduitId))
                    .OrderBy(l => parId[l.ProduitId].Nom).ThenBy(l => l.CategorieVehiculeId)
                    .Select(l => new LigneFicheDto(l.Id, l.ProduitId, parId[l.ProduitId].Nom, parId[l.ProduitId].Unite, l.CategorieVehiculeId,
                        l.CategorieVehiculeId is { } c ? nomsCategories.GetValueOrDefault(c) : null, l.QuantiteParVoiture,
                        Math.Round(1 / l.QuantiteParVoiture, 1), couts ? Arrondi.Dinars(l.QuantiteParVoiture * parId[l.ProduitId].CoutMoyen) : null,
                        l.Note)).ToList())).ToList(),
                produits.Where(p => p.Actif).Select(p => new ChoixProduitDto(p.Id, p.Nom, p.Unite, p.Quantite)).ToList(),
                categories,
                await db.Reglages.AsNoTracking().Select(r => r.ConsommationAutomatique).FirstOrDefaultAsync(ct),
                await droits.AAsync(moi, Modules.ProduitsFournisseurs),
                couts));
        }).RequireAuthorization(AccesModuleHandler.Politique(Modules.Stock)).WithTags("Stock");

        var fiches = app.MapGroup("/api/stock/consommations").RequireAuthorization(AccesModuleHandler.Politique(Modules.ProduitsFournisseurs))
            .WithTags("Stock");

        fiches.MapPost("", async (SaisieConsommation s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (!await db.Services.AnyAsync(x => x.Id == s.ServiceId, ct))
                return Erreur("Ce service n'existe pas.");
            if (!await db.Produits.AnyAsync(p => p.Id == s.ProduitId && p.Actif, ct))
                return Erreur("Ce produit n'existe pas ou est désactivé.");
            if (s.CategorieVehiculeId is { } cat && !await db.CategoriesVehicule.AnyAsync(c => c.Id == cat, ct))
                return Erreur("Cette catégorie de véhicule n'existe pas.");
            if (await db.ConsommationsService.AnyAsync(c => c.ServiceId == s.ServiceId && c.ProduitId == s.ProduitId
                    && c.CategorieVehiculeId == s.CategorieVehiculeId, ct))
                return Results.Conflict(new { erreur = "Ce produit est déjà dans la fiche de ce service pour cette catégorie : modifiez sa quantité." });
            ConsommationService ligne;
            try
            {
                ligne = ConsommationService.Creer(s.ServiceId, s.ProduitId, s.CategorieVehiculeId, s.QuantiteParVoiture, s.Note);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.ConsommationsService.Add(ligne);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Ce produit vient d'être ajouté à cette fiche." });
            }
            return Results.Created($"/api/stock/consommations/{ligne.Id}", new { ligne.Id });
        });

        fiches.MapPut("/{id:guid}", async (Guid id, ModificationConsommation s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var ligne = await db.ConsommationsService.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (ligne is null)
                return Results.NotFound();
            try
            {
                ligne.Modifier(s.QuantiteParVoiture, s.Note);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Une ligne de fiche est un réglage, pas une écriture financière : elle se retire (les sorties déjà faites restent).
        fiches.MapDelete("/{id:guid}", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
            await db.ConsommationsService.Where(c => c.Id == id).ExecuteDeleteAsync(ct) == 1 ? Results.NoContent() : Results.NotFound());

        app.MapPut("/api/stock/consommations/automatique", async (SaisieAutomatique s, AounAutoDbContext db, CancellationToken ct) =>
        {
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.ConsommationAutomatique, s.Active), ct);
            return Results.NoContent();
        }).RequireAuthorization("Admin").WithTags("Stock");

        var sortir = app.MapGroup("/api/stock").RequireAuthorization(AccesModuleHandler.Politique(Modules.StockSortir)).WithTags("Stock");

        sortir.MapGet("/voitures/{passageId:guid}", async (Guid passageId, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var passage = await db.Passages.AsNoTracking().Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == passageId, ct);
            if (passage is null)
                return Results.NotFound();
            var couts = await droits.AAsync(moi, Modules.AchatsTous);
            var mouvements = await db.MouvementsStock.AsNoTracking().Where(m => m.PassageId == passageId).OrderBy(m => m.Le).ToListAsync(ct);
            var produits = await db.Produits.AsNoTracking().OrderBy(p => p.Nom).ToListAsync(ct);
            var parId = produits.ToDictionary(p => p.Id);
            var noms = await AchatsEndpoints.NomsAsync(db, mouvements.Select(m => m.FaitPar), ct);
            var annulees = mouvements.Where(m => m.MouvementAnnuleId is not null).Select(m => m.MouvementAnnuleId!.Value).ToHashSet();
            var service = passage.ServiceId is { } sid
                ? await db.Services.AsNoTracking().Where(s => s.Id == sid).Select(s => s.Nom).SingleOrDefaultAsync(ct)
                : null;
            var fiche = passage.ServiceId is { } id
                ? ConsommationService.PourVoiture(await db.ConsommationsService.AsNoTracking().Where(c => c.ServiceId == id).ToListAsync(ct),
                        passage.Vehicule.CategorieVehiculeId)
                    .Where(c => parId.ContainsKey(c.ProduitId))
                    .Select(c => new PropositionDto(c.ProduitId, parId[c.ProduitId].Nom, parId[c.ProduitId].Unite, c.QuantiteParVoiture,
                        parId[c.ProduitId].Quantite)).ToList()
                : [];
            // Coût des produits : sorties moins annulations, au coût moyen du moment de la sortie.
            var cout = Arrondi.Dinars(-mouvements.Sum(m => m.Quantite * m.CoutUnitaire));
            return Results.Ok(new VoitureStockDto(passage.Id, passage.Vehicule.Immatriculation, passage.Vehicule.Modele, passage.Travaux, service,
                passage.Etape, passage.MontantTtc,
                mouvements.Where(m => m.Type != TypeMouvement.AnnulationSortie).Select(m => new SortieDto(m.Id, m.ProduitId,
                    parId.TryGetValue(m.ProduitId, out var p) ? p.Nom : "?", p?.Unite ?? UniteProduit.Piece, -m.Quantite,
                    couts ? Arrondi.Dinars(-m.Quantite * m.CoutUnitaire) : null, m.Type, m.Motif, noms.GetValueOrDefault(m.FaitPar, "?"), m.Le,
                    annulees.Contains(m.Id))).ToList(),
                couts ? cout : null,
                couts && passage.MontantTtc is { } montant ? montant - cout : null,
                fiche,
                mouvements.Any(m => m.Type == TypeMouvement.ConsommationPrestation),
                produits.Where(x => x.Actif).Select(x => new ChoixProduitDto(x.Id, x.Nom, x.Unite, x.Quantite)).ToList(),
                couts));
        });

        sortir.MapPost("/voitures/{passageId:guid}/sorties", async (Guid passageId, SaisieSorties s, AounAutoDbContext db, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (!await db.Passages.AnyAsync(p => p.Id == passageId, ct))
                return Results.NotFound();
            var lignes = (s.Lignes ?? []).Where(l => l.Quantite != 0).ToList();
            if (lignes.Count == 0)
                return Erreur("Indiquez au moins un produit et sa quantité.");
            if (lignes.Any(l => l.Quantite < 0))
                return Erreur("Une quantité ne peut pas être négative.");
            if (lignes.Select(l => l.ProduitId).Distinct().Count() != lignes.Count)
                return Erreur("Un même produit apparaît deux fois : additionnez les quantités.");
            var ids = lignes.Select(l => l.ProduitId).ToList();
            var produits = await db.Produits.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
            if (produits.Count != ids.Count || produits.Values.Any(p => !p.Actif))
                return Erreur("Un produit n'existe plus ou est désactivé.");
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            try
            {
                foreach (var l in lignes)
                    db.MouvementsStock.Add(MouvementStock.Appliquer(produits[l.ProduitId], TypeMouvement.SortieVoiture, -l.Quantite, 0, null, null,
                        s.Motif, par, maintenant, passageId));
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            JournalFinancier.Ecrire(db, "Stock", passageId, null, "Sortie vers une voiture", new { Produits = lignes.Count }, s.Motif, par, maintenant);
            return await SauverSortiesAsync(passageId, db, ct);
        });

        sortir.MapPost("/voitures/{passageId:guid}/fiche", async (Guid passageId, AounAutoDbContext db, ServiceConsommation consommation,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (!await db.Passages.AnyAsync(p => p.Id == passageId, ct))
                return Results.NotFound();
            if (await db.MouvementsStock.AnyAsync(m => m.PassageId == passageId && m.Type == TypeMouvement.ConsommationPrestation, ct))
                return Erreur("La fiche de consommation a déjà été appliquée à cette voiture.");
            if (await consommation.AppliquerAsync(passageId, CaisseEndpoints.IdDe(moi), horloge.GetUtcNow(), ct) == 0)
                return Erreur("Rien à sortir : pas de fiche pour ce service, ou ses produits sont en rupture.");
            return await SauverSortiesAsync(passageId, db, ct);
        });

        sortir.MapPost("/sorties/{id:guid}/annuler", async (Guid id, SaisieMotif s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var sortie = await db.MouvementsStock.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct);
            if (sortie is null || sortie.Type is not (TypeMouvement.SortieVoiture or TypeMouvement.ConsommationPrestation))
                return Results.NotFound();
            if (await db.MouvementsStock.AnyAsync(m => m.MouvementAnnuleId == id, ct))
                return Erreur("Cette sortie est déjà annulée.");
            var produit = await db.Produits.SingleAsync(p => p.Id == sortie.ProduitId, ct);
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            try
            {
                // Le produit revient au coût auquel il était sorti.
                db.MouvementsStock.Add(MouvementStock.Appliquer(produit, TypeMouvement.AnnulationSortie, -sortie.Quantite, sortie.CoutUnitaire, null, null,
                    s.Motif, par, maintenant, sortie.PassageId, sortie.Id));
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            JournalFinancier.Ecrire(db, "Stock", sortie.PassageId ?? produit.Id, null, "Sortie annulée",
                new { Produit = produit.Nom, Quantite = -sortie.Quantite }, s.Motif, par, maintenant);
            return await SauverAsync(db, ct);
        });

        return app;
    }

    /// <summary>Produits sortis à la main : l'alerte « stock non sorti » de la voiture disparaît avec la même sauvegarde.</summary>
    private static async Task<IResult> SauverSortiesAsync(Guid passageId, AounAutoDbContext db, CancellationToken ct)
    {
        (await db.Passages.SingleAsync(p => p.Id == passageId, ct)).StockNonSorti = false;
        return await SauverAsync(db, ct);
    }

    private static async Task<IResult> SauverAsync(AounAutoDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { erreur = "Le stock vient de changer : réessayez." });
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { erreur = "Cette sortie vient déjà d'être annulée." });
        }
        return Results.NoContent();
    }

    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
