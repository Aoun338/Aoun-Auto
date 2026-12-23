using System.Security.Claims;
using AounAuto.Api.Caisse;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record SaisieLigneCommande(Guid? ProduitId, string? Libelle, decimal? Quantite, Guid? FournisseurId);
public sealed record SaisieQuantite(decimal Quantite);
public sealed record SaisieFournisseurLigne(Guid FournisseurId);
public sealed record SaisieNote(string? Note);
public sealed record SaisieEnvoi(DateOnly? LivraisonPrevue);

public sealed record LigneCommandeDto(Guid Id, Guid? ProduitId, string Libelle, string? Marque, string? Reference, UniteProduit? Unite, decimal Quantite,
    decimal QuantiteRecue, decimal Reste, decimal? Stock, decimal? Seuil, decimal? PrixEstime, bool Automatique);

public sealed record AchatCommandeDto(Guid Id, DateOnly Date, string? NumeroFacture);

public sealed record CommandeDto(Guid Id, int Numero, Guid? FournisseurId, string? Fournisseur, string? Telephone, StatutCommande Statut, string? Note,
    string? CreePar, DateTimeOffset CreeLe, string? ValideePar, DateTimeOffset? ValideeLe, string? EnvoyeePar, DateTimeOffset? EnvoyeeLe,
    DateOnly? LivraisonPrevue, bool EnRetard, string? Motif, DateTimeOffset? TermineeLe, List<LigneCommandeDto> Lignes, decimal? TotalEstime,
    int LignesSansPrix, string? Message, string? LienWhatsApp, bool PeutRecevoir, List<AchatCommandeDto> Achats);

public sealed record CommandesDto(List<CommandeDto> Commandes, bool PeutValider, bool VoitLesCouts, bool PeutSaisirAchat);

public sealed record ReferencesCommandeDto(List<ChoixDto> Fournisseurs, List<ProduitChoixDto> Produits);

/// <summary>Commandes fournisseurs : préparées par l'appli ou l'équipe, validées par l'admin, envoyées puis reçues par un achat.</summary>
public static class CommandesEndpoints
{
    private const int TermineesMaximum = 100;

    public static IEndpointRouteBuilder MapCommandes(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/commandes").RequireAuthorization(AccesModuleHandler.Politique(Modules.Commandes)).WithTags("Commandes");

        groupe.MapGet("", async (bool? terminees, AounAutoDbContext db, VerificationDroits droits, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var requete = db.CommandesFournisseur.AsNoTracking().Include(c => c.Lignes);
            var commandes = terminees == true
                ? await requete.Where(c => c.Statut == StatutCommande.Recue || c.Statut == StatutCommande.Annulee)
                    .OrderByDescending(c => c.TermineeLe).Take(TermineesMaximum).ToListAsync(ct)
                : await requete.Where(c => c.Statut != StatutCommande.Recue && c.Statut != StatutCommande.Annulee)
                    .OrderBy(c => c.CreeLe).ToListAsync(ct);
            return Results.Ok(await DtosAsync(db, commandes, droits, moi, HeureTunisie.Jour(horloge.GetUtcNow()), ct));
        });

        groupe.MapGet("/{id:guid}", async (Guid id, AounAutoDbContext db, VerificationDroits droits, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var commande = await db.CommandesFournisseur.AsNoTracking().Include(c => c.Lignes).SingleOrDefaultAsync(c => c.Id == id, ct);
            return commande is null
                ? Results.NotFound()
                : Results.Ok((await DtosAsync(db, [commande], droits, moi, HeureTunisie.Jour(horloge.GetUtcNow()), ct)).Commandes[0]);
        });

        groupe.MapGet("/references", async (AounAutoDbContext db, CancellationToken ct) => Results.Ok(new ReferencesCommandeDto(
            await db.Fournisseurs.AsNoTracking().Where(f => f.Actif).OrderBy(f => f.Nom).Select(f => new ChoixDto(f.Id, f.Nom)).ToListAsync(ct),
            await db.Produits.AsNoTracking().Where(p => p.Actif).OrderBy(p => p.Nom)
                .Select(p => new ProduitChoixDto(p.Id, p.Nom, p.Marque, p.Reference, p.CategorieId, p.Unite, p.Quantite)).ToListAsync(ct))));

        groupe.MapPost("/verifier", async (PreparationCommandes preparation, CancellationToken ct) =>
            Results.Ok(new { ajoutes = await preparation.PreparerAsync(ct) }));

        // Un produit du stock ou une pièce au nom libre rejoint la commande à valider de son fournisseur (créée si besoin).
        groupe.MapPost("/lignes", async (SaisieLigneCommande s, AounAutoDbContext db, AlerteCommande alerte, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            Produit? produit = null;
            if (s.ProduitId is { } pid && (produit = await db.Produits.SingleOrDefaultAsync(p => p.Id == pid && p.Actif, ct)) is null)
                return Erreur("Ce produit n'existe plus ou est désactivé.");
            var fournisseurId = s.FournisseurId ?? produit?.FournisseurId;
            if (fournisseurId is { } fid && !await db.Fournisseurs.AnyAsync(f => f.Id == fid && f.Actif, ct))
            {
                if (s.FournisseurId is not null)
                    return Erreur("Ce fournisseur n'existe plus ou est désactivé.");
                fournisseurId = null; // fournisseur habituel désactivé : à choisir dans la commande
            }
            if (produit is null && s.Quantite is null)
                return Erreur("Indiquez la quantité à commander.");

            // Déjà préparé pour un autre fournisseur : on ne le commande pas deux fois sans le dire.
            if (produit is not null && await db.CommandesFournisseur.AsNoTracking().Where(c => c.Statut == StatutCommande.AValider
                    && c.FournisseurId != fournisseurId && c.Lignes.Any(l => l.ProduitId == produit.Id)).Select(c => (int?)c.Numero)
                    .FirstOrDefaultAsync(ct) is { } autre)
                return Results.Conflict(new { erreur = $"Ce produit est déjà dans la commande n° {autre}, à valider." });

            var (commande, nouvelle) = await BrouillonAsync(db, fournisseurId, moi, horloge, ct);
            try
            {
                commande.Ajouter(produit?.Id, produit?.Nom ?? s.Libelle, s.Quantite ?? QuantiteACommander.Pour(produit!),
                    produit is null ? null : await PreparationCommandes.DernierPrixAsync(db, produit.Id, ct), automatique: false);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            produit?.ReprendreCommande();
            if (await SauverAsync(db, ct) is { } conflit)
                return conflit;
            if (nouvelle)
                await alerte.PrevenirAdminAsync(commande, moi, ct);
            return Results.Created($"/api/commandes/{commande.Id}", new { commande.Id });
        });

        groupe.MapPut("/{id:guid}/lignes/{ligneId:guid}", (Guid id, Guid ligneId, SaisieQuantite s, AounAutoDbContext db, CancellationToken ct) =>
            AgirAsync(db, id, c => c.ModifierQuantite(ligneId, s.Quantite), ct));

        groupe.MapPut("/{id:guid}/note", (Guid id, SaisieNote s, AounAutoDbContext db, CancellationToken ct) =>
            AgirAsync(db, id, c => c.Annoter(s.Note), ct));

        groupe.MapDelete("/{id:guid}/lignes/{ligneId:guid}", async (Guid id, Guid ligneId, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var commande = await LireAsync(db, id, ct);
            if (commande is null)
                return Results.NotFound();
            try
            {
                var ligne = commande.Retirer(ligneId);
                if (ligne.ProduitId is { } pid)
                    (await db.Produits.SingleAsync(p => p.Id == pid, ct)).EcarterCommande(horloge.GetUtcNow());
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            if (commande.Lignes.Count == 0)
                db.CommandesFournisseur.Remove(commande);
            return await SauverAsync(db, ct) ?? Results.NoContent();
        });

        // La ligne passe dans la commande à valider du fournisseur choisi, qui devient le fournisseur habituel si le produit n'en avait pas.
        groupe.MapPut("/{id:guid}/lignes/{ligneId:guid}/fournisseur", async (Guid id, Guid ligneId, SaisieFournisseurLigne s, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var commande = await LireAsync(db, id, ct);
            if (commande is null)
                return Results.NotFound();
            if (!await db.Fournisseurs.AnyAsync(f => f.Id == s.FournisseurId && f.Actif, ct))
                return Erreur("Ce fournisseur n'existe plus ou est désactivé.");
            if (commande.FournisseurId == s.FournisseurId)
                return Results.NoContent();
            var (cible, _) = await BrouillonAsync(db, s.FournisseurId, moi, horloge, ct);
            try
            {
                var ligne = commande.Retirer(ligneId);
                // Un choix fait à la main : la ligne ne suit plus le calcul de l'appli.
                cible.Ajouter(ligne.ProduitId, ligne.Libelle, ligne.Quantite, ligne.PrixEstime, automatique: false);
                if (ligne.ProduitId is { } pid)
                    (await db.Produits.SingleAsync(p => p.Id == pid, ct)).ChoisirFournisseurHabituel(s.FournisseurId);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            if (commande.Lignes.Count == 0)
                db.CommandesFournisseur.Remove(commande);
            return await SauverAsync(db, ct) ?? Results.NoContent();
        });

        app.MapPost("/api/commandes/{id:guid}/valider", async (Guid id, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) => await AgirAsync(db, id, c =>
        {
            c.Valider(CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
            Journal(db, c, "Validation", null, moi, horloge);
        }, ct)).RequireAuthorization(AccesModuleHandler.Politique(Modules.CommandesValider)).WithTags("Commandes");

        groupe.MapPost("/{id:guid}/envoyee", async (Guid id, SaisieEnvoi s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            if (s.LivraisonPrevue < HeureTunisie.Jour(maintenant))
                return Erreur("La date de livraison ne peut pas être passée.");
            return await AgirAsync(db, id, c =>
            {
                c.MarquerEnvoyee(s.LivraisonPrevue, CaisseEndpoints.IdDe(moi), maintenant);
                Journal(db, c, "Envoi au fournisseur", null, moi, horloge);
            }, ct);
        });

        groupe.MapPost("/{id:guid}/clore", async (Guid id, SaisieMotif s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) => await AgirAsync(db, id, c =>
        {
            c.Clore(s.Motif, horloge.GetUtcNow());
            Journal(db, c, "Terminée sans le reste", c.Motif, moi, horloge);
        }, ct));

        groupe.MapPost("/{id:guid}/annuler", async (Guid id, SaisieMotif s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var commande = await LireAsync(db, id, ct);
            if (commande is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            try
            {
                commande.Annuler(s.Motif, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            var ids = commande.Lignes.Where(l => l.ProduitId is not null).Select(l => l.ProduitId!.Value).ToList();
            foreach (var p in await db.Produits.Where(p => ids.Contains(p.Id)).ToListAsync(ct))
                p.EcarterCommande(maintenant);
            Journal(db, commande, "Annulation", commande.Motif, moi, horloge);
            return await SauverAsync(db, ct) ?? Results.NoContent();
        });

        return app;
    }

    private static Task<CommandeFournisseur?> LireAsync(AounAutoDbContext db, Guid id, CancellationToken ct) =>
        db.CommandesFournisseur.Include(c => c.Lignes).SingleOrDefaultAsync(c => c.Id == id, ct);

    /// <summary>La commande à valider de ce fournisseur, ou une nouvelle.</summary>
    private static async Task<(CommandeFournisseur Commande, bool Nouvelle)> BrouillonAsync(AounAutoDbContext db, Guid? fournisseurId,
        ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct)
    {
        if (await db.CommandesFournisseur.Include(c => c.Lignes)
                .SingleOrDefaultAsync(c => c.Statut == StatutCommande.AValider && c.FournisseurId == fournisseurId, ct) is { } existante)
            return (existante, false);
        var commande = CommandeFournisseur.Creer(fournisseurId, CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
        db.CommandesFournisseur.Add(commande);
        return (commande, true);
    }

    private static async Task<IResult> AgirAsync(AounAutoDbContext db, Guid id, Action<CommandeFournisseur> action, CancellationToken ct)
    {
        var commande = await LireAsync(db, id, ct);
        if (commande is null)
            return Results.NotFound();
        try
        {
            action(commande);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return Erreur(e.Message);
        }
        return await SauverAsync(db, ct) ?? Results.NoContent();
    }

    /// <summary>null = enregistré.</summary>
    private static async Task<IResult?> SauverAsync(AounAutoDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { erreur = "Cette commande vient de changer : rechargez la page et réessayez." });
        }
    }

    private static void Journal(AounAutoDbContext db, CommandeFournisseur c, string action, string? motif, ClaimsPrincipal moi, TimeProvider horloge) =>
        JournalFinancier.Ecrire(db, "Commande", c.Id, null, action, new { c.Numero, c.TotalEstime, Lignes = c.Lignes.Count }, motif,
            CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());

    private static async Task<CommandesDto> DtosAsync(AounAutoDbContext db, List<CommandeFournisseur> commandes, VerificationDroits droits,
        ClaimsPrincipal moi, DateOnly aujourdhui, CancellationToken ct)
    {
        var couts = await droits.AAsync(moi, Modules.AchatsTous);
        var idsProduits = commandes.SelectMany(c => c.Lignes).Where(l => l.ProduitId is not null).Select(l => l.ProduitId!.Value).Distinct().ToList();
        var produits = await db.Produits.AsNoTracking().Where(p => idsProduits.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var idsFournisseurs = commandes.Where(c => c.FournisseurId is not null).Select(c => c.FournisseurId!.Value).Distinct().ToList();
        var fournisseurs = await db.Fournisseurs.AsNoTracking().Where(f => idsFournisseurs.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        var noms = await AchatsEndpoints.NomsAsync(db,
            commandes.SelectMany(c => new[] { c.CreePar, c.ValideePar, c.EnvoyeePar }).Where(i => i is not null).Select(i => i!.Value), ct);
        var garage = await db.Reglages.AsNoTracking().Select(r => r.Nom).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(garage))
            garage = "Aoun Auto";

        var idsLignes = commandes.SelectMany(c => c.Lignes).Select(l => l.Id).ToList();
        var achats = (await (from l in db.LignesAchat.AsNoTracking()
                             join a in db.Achats.AsNoTracking() on l.AchatId equals a.Id
                             where l.LigneCommandeId != null && idsLignes.Contains(l.LigneCommandeId.Value) && a.Statut != StatutAchat.Annule
                             select new { Ligne = l.LigneCommandeId!.Value, a.Id, a.Date, a.NumeroFacture }).ToListAsync(ct))
            .ToLookup(x => x.Ligne, x => new AchatCommandeDto(x.Id, x.Date, x.NumeroFacture));

        return new CommandesDto(commandes.Select(c =>
        {
            var f = c.FournisseurId is { } fid ? fournisseurs.GetValueOrDefault(fid) : null;
            var message = c.PeutRecevoir ? c.MessageFournisseur(garage, produits) : null; // rien à envoyer avant la validation
            return new CommandeDto(c.Id, c.Numero, c.FournisseurId, f?.Nom, f?.Telephone, c.Statut, c.Note, Nom(c.CreePar), c.CreeLe,
                Nom(c.ValideePar), c.ValideeLe, Nom(c.EnvoyeePar), c.EnvoyeeLe, c.LivraisonPrevue,
                c.LivraisonPrevue < aujourdhui && c.PeutRecevoir, c.Motif, c.TermineeLe,
                c.Lignes.OrderBy(l => l.Libelle, StringComparer.OrdinalIgnoreCase).Select(l =>
                {
                    var p = l.ProduitId is { } pid ? produits.GetValueOrDefault(pid) : null;
                    return new LigneCommandeDto(l.Id, l.ProduitId, l.Libelle, p?.Marque, p?.Reference, p?.Unite, l.Quantite, l.QuantiteRecue, l.Reste,
                        p?.Quantite, p?.SeuilMinimum, couts ? l.PrixEstime : null, l.Automatique);
                }).ToList(),
                couts ? c.TotalEstime : null, couts ? c.Lignes.Count(l => l.PrixEstime is null) : 0, message,
                message is not null && NumeroTelephone.TryNormaliser(f?.Telephone, out var tel)
                    ? $"https://wa.me/{tel[1..]}?text={Uri.EscapeDataString(message)}"
                    : null,
                c.PeutRecevoir, c.Lignes.SelectMany(l => achats[l.Id]).Distinct().OrderBy(a => a.Date).ToList());
        }).ToList(), await droits.AAsync(moi, Modules.CommandesValider), couts, await droits.AAsync(moi, Modules.Achats));

        string? Nom(Guid? id) => id is { } i ? noms.GetValueOrDefault(i, "?") : null;
    }

    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
