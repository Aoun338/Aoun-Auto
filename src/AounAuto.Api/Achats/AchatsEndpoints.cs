using AounAuto.Api.Comptes;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AounAuto.Api.Caisse;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record SaisieLigneAchat(Guid? ProduitId, string? Libelle, decimal Quantite, decimal PrixUnitaireHt, decimal TauxTva, decimal Remise = 0);

public sealed record SaisieAchat(Guid? FournisseurId, DateOnly Date, string? NumeroFacture, int CategorieId, List<SaisieLigneAchat>? Lignes,
    decimal Timbre, decimal? TotalFacture, PayePar PayePar, Guid? EmployeId, ModePaiement ModePaiement, bool Paye, string? Note,
    bool ConfirmerDoublon = false, bool ConfirmerEspeces = false, bool DemanderRemboursement = false, Guid? MachineId = null);

public sealed record LienMachine(Guid? MachineId);

public sealed record SaisieAnnulation(string? Motif);

public sealed record AchatResumeDto(Guid Id, DateOnly Date, string? Fournisseur, string? NumeroFacture, string Categorie, decimal TotalTtc,
    PayePar PayePar, string? Employe, ModePaiement ModePaiement, bool Paye, StatutAchat Statut, int Justificatifs, string SaisiPar);

public sealed record LigneAchatDto(Guid Id, Guid? ProduitId, string Libelle, decimal Quantite, string? Unite, decimal PrixUnitaireHt, decimal TauxTva,
    decimal Remise, decimal TotalHt, decimal TotalTva, decimal TotalTtc);

public sealed record JustificatifDto(Guid Id, string TypeContenu, long Octets, DateTimeOffset AjouteLe);

public sealed record AchatDto(Guid Id, DateOnly Date, Guid? FournisseurId, string? Fournisseur, string? MatriculeFournisseur, string? NumeroFacture,
    int CategorieId, string Categorie, List<LigneAchatDto> Lignes, decimal TotalHt, decimal TotalTva, decimal Timbre, decimal TotalTtc,
    decimal? TotalFacture, decimal? Ecart, PayePar PayePar, string? Employe, ModePaiement ModePaiement, bool Paye, StatutAchat Statut,
    string? Note, string SaisiPar, DateTimeOffset SaisiLe, string? ValidePar, DateTimeOffset? ValideLe, string? AnnulePar,
    DateTimeOffset? AnnuleLe, string? MotifAnnulation, Guid? DepenseId, List<JustificatifDto> Justificatifs, bool PeutValider,
    Guid? MachineId = null, string? Machine = null);

public sealed record CategorieDto(int Id, string Nom, ColonneDepense ColonneCaisse, bool Active);
public sealed record ProduitChoixDto(Guid Id, string Nom, string? Marque, string? Reference, int CategorieId, UniteProduit Unite, decimal Quantite);
public sealed record ChoixDto(Guid Id, string Nom);
public sealed record ReferencesAchatDto(List<CategorieDto> Categories, List<ChoixDto> Fournisseurs, List<ChoixDto> Employes,
    List<ProduitChoixDto> Produits, List<ChoixDto> Machines);

/// <summary>Achats : factures fournisseurs, justificatifs, entrées en stock, lien avec la caisse du jour.</summary>
public static class AchatsEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Un envoi complet : tous les fichiers permis, plus la saisie. Sans cela, le serveur refuse tout envoi de plus de 30 Mo environ.</summary>
    private static readonly Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute TailleEnvoi =
        new(PieceJointe.MaximumParAchat * PieceJointe.TailleMaximum + 1024 * 1024);

    public static IEndpointRouteBuilder MapAchats(this IEndpointRouteBuilder app)
    {
        var saisir = app.MapGroup("/api/achats").RequireAuthorization(AccesModuleHandler.Politique(Modules.Achats)).WithTags("Achats");

        saisir.MapGet("/references", async (AounAutoDbContext db, CancellationToken ct) => Results.Ok(new ReferencesAchatDto(
            await db.CategoriesProduit.AsNoTracking().Where(c => c.Active).OrderBy(c => c.Ordre)
                .Select(c => new CategorieDto(c.Id, c.Nom, c.ColonneCaisse, c.Active)).ToListAsync(ct),
            await db.Fournisseurs.AsNoTracking().Where(f => f.Actif).OrderBy(f => f.Nom).Select(f => new ChoixDto(f.Id, f.Nom)).ToListAsync(ct),
            await db.Employes.AsNoTracking().Where(e => e.Actif).OrderBy(e => e.Nom).Select(e => new ChoixDto(e.Id, e.Nom)).ToListAsync(ct),
            await db.Produits.AsNoTracking().Where(p => p.Actif).OrderBy(p => p.Nom)
                .Select(p => new ProduitChoixDto(p.Id, p.Nom, p.Marque, p.Reference, p.CategorieId, p.Unite, p.Quantite)).ToListAsync(ct),
            await db.ModuleActifAsync(Modules.Machines, ct)
                ? await db.Machines.AsNoTracking().Where(m => m.Active).OrderBy(m => m.Nom).Select(m => new ChoixDto(m.Id, m.Nom)).ToListAsync(ct)
                : [])));

        // Fournisseur créé depuis le formulaire d'achat (nom seulement ; la fiche se complète dans Fournisseurs).
        saisir.MapPost("/fournisseurs", async (SaisieFournisseur s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
            await StockEndpoints.CreerFournisseurAsync(s, db, horloge, ct));

        // Produit créé depuis le formulaire d'achat (nom, unité, marque, référence) ; la fiche se complète dans Stock.
        saisir.MapPost("/produits", async (SaisieProduit s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
            await StockEndpoints.CreerProduitAsync(s, db, horloge, ct));

        saisir.MapGet("", async (DateOnly? du, DateOnly? au, Guid? fournisseurId, int? categorieId, StatutAchat? statut, PayePar? payePar,
            AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var requete = db.Achats.AsNoTracking();
            if (!await droits.AAsync(moi, Modules.AchatsTous))
            {
                var id = CaisseEndpoints.IdDe(moi);
                requete = requete.Where(a => a.CreePar == id);
            }
            if (du is { } d) requete = requete.Where(a => a.Date >= d);
            if (au is { } f) requete = requete.Where(a => a.Date <= f);
            if (fournisseurId is { } fo) requete = requete.Where(a => a.FournisseurId == fo);
            if (categorieId is { } c) requete = requete.Where(a => a.CategorieId == c);
            if (statut is { } st) requete = requete.Where(a => a.Statut == st);
            if (payePar is { } pp) requete = requete.Where(a => a.PayePar == pp);

            var achats = await requete.OrderByDescending(a => a.Date).ThenByDescending(a => a.CreeLe).Take(500).ToListAsync(ct);
            var noms = await NomsAsync(db, achats.Select(a => a.CreePar), ct);
            var fournisseurs = await db.Fournisseurs.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nom, ct);
            var categories = await db.CategoriesProduit.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nom, ct);
            var employes = await db.Employes.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nom, ct);
            var ids = achats.Select(a => a.Id).ToList();
            var pieces = await db.PiecesJointes.AsNoTracking().Where(p => ids.Contains(p.AchatId)).GroupBy(p => p.AchatId)
                .Select(g => new { g.Key, Nombre = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Nombre, ct);
            return Results.Ok(achats.Select(a => new AchatResumeDto(a.Id, a.Date,
                a.FournisseurId is { } fid ? fournisseurs.GetValueOrDefault(fid) : null, a.NumeroFacture, categories.GetValueOrDefault(a.CategorieId, "?"),
                a.TotalTtc, a.PayePar, a.EmployeId is { } eid ? employes.GetValueOrDefault(eid) : null, a.ModePaiement, a.Paye, a.Statut,
                pieces.GetValueOrDefault(a.Id), noms.GetValueOrDefault(a.CreePar, "?"))).ToList());
        });

        saisir.MapGet("/{id:guid}", async (Guid id, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var achat = await db.Achats.AsNoTracking().Include(a => a.Lignes).SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null || !await PeutVoirAsync(achat, droits, moi))
                return Results.NotFound();
            return Results.Ok(await DetailAsync(db, achat, await droits.AAsync(moi, Modules.AchatsValider), ct));
        });

        saisir.MapPost("", async (HttpRequest requete, AounAutoDbContext db, IStockageFactures stockage, TimeProvider horloge,
            AlerteRemboursement alerte, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (!requete.HasFormContentType)
                return Results.BadRequest(new { erreur = "Envoyez l'achat en formulaire (achat + fichiers)." });
            var formulaire = await requete.ReadFormAsync(ct);
            SaisieAchat? s;
            try
            {
                s = JsonSerializer.Deserialize<SaisieAchat>(formulaire["achat"].ToString(), Json);
            }
            catch (JsonException)
            {
                s = null;
            }
            if (s is null)
                return Results.BadRequest(new { erreur = "Achat illisible." });
            return await CreerAsync(s, formulaire.Files.GetFiles("fichiers"), db, stockage, horloge, alerte, moi, ct);
        }).WithMetadata(TailleEnvoi).DisableAntiforgery(); // appel authentifié par jeton Bearer, pas par cookie : pas de risque CSRF

        saisir.MapPost("/{id:guid}/justificatifs", async (Guid id, HttpRequest requete, AounAutoDbContext db, IStockageFactures stockage,
            VerificationDroits droits, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var achat = await db.Achats.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null || !await PeutVoirAsync(achat, droits, moi))
                return Results.NotFound();
            if (achat.Statut == StatutAchat.Annule)
                return Results.BadRequest(new { erreur = "Cet achat est annulé." });
            if (!requete.HasFormContentType)
                return Results.BadRequest(new { erreur = "Aucun fichier reçu." });
            var fichiers = (await requete.ReadFormAsync(ct)).Files.GetFiles("fichiers");
            if (fichiers.Count == 0)
                return Results.BadRequest(new { erreur = "Aucun fichier reçu." });
            var deja = await db.PiecesJointes.CountAsync(p => p.AchatId == id, ct);
            if (deja + fichiers.Count > PieceJointe.MaximumParAchat)
                return Results.BadRequest(new { erreur = $"{PieceJointe.MaximumParAchat} justificatifs au maximum par achat." });
            var lus = await LireFichiersAsync(fichiers, db, ct);
            if (lus.Erreur is { } erreur)
                return erreur;
            var enregistres = await EnregistrerFichiersAsync(lus.Fichiers, id, stockage, horloge.GetUtcNow(), CaisseEndpoints.IdDe(moi), db, ct);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                foreach (var f in enregistres) stockage.Supprimer(f);
                throw;
            }
            return Results.NoContent();
        }).WithMetadata(TailleEnvoi).DisableAntiforgery();

        saisir.MapGet("/justificatifs/{id:guid}", async (Guid id, AounAutoDbContext db, IStockageFactures stockage, VerificationDroits droits,
            ClaimsPrincipal moi, HttpContext http, CancellationToken ct) =>
        {
            var piece = await db.PiecesJointes.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
            if (piece is null)
                return Results.NotFound();
            var achat = await db.Achats.AsNoTracking().SingleAsync(a => a.Id == piece.AchatId, ct);
            if (!await PeutVoirAsync(achat, droits, moi) || stockage.Ouvrir(piece.Fichier) is not { } flux)
                return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable"; // un justificatif ne change jamais
            return Results.File(flux, piece.TypeContenu, piece.TypeContenu == "application/pdf" ? $"facture-{piece.Id:N}.pdf" : null);
        });

        // Relier (ou détacher) un achat déjà saisi à la machine qu'il répare : ni les montants ni le stock ne changent.
        saisir.MapPut("/{id:guid}/machine", async (Guid id, LienMachine l, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var achat = await db.Achats.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null || !await PeutVoirAsync(achat, droits, moi))
                return Results.NotFound();
            if (l.MachineId is { } mid && !await db.Machines.AnyAsync(m => m.Id == mid, ct))
                return Erreur("Cette machine n'existe pas.");
            achat.LierMachine(l.MachineId);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        var valider = app.MapGroup("/api/achats").RequireAuthorization(AccesModuleHandler.Politique(Modules.AchatsValider)).WithTags("Achats");

        valider.MapPost("/{id:guid}/valider", async (Guid id, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var achat = await db.Achats.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null)
                return Results.NotFound();
            if (achat.Statut == StatutAchat.Annule)
                return Results.BadRequest(new { erreur = "Cet achat est annulé." });
            achat.Valider(CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
            JournalFinancier.Ecrire(db, "Achat", achat.Id, achat.Id, "Validation", null, null, CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        valider.MapPost("/{id:guid}/annuler", async (Guid id, SaisieAnnulation s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var achat = await db.Achats.Include(a => a.Lignes).SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            // L'argent déjà versé (fournisseur ou remboursement) doit d'abord être annulé : rien ne disparaît sans trace.
            if (await db.Reglements.Where(r => r.AchatId == id).SumAsync(r => (decimal?)r.Montant, ct) is > 0)
                return Results.BadRequest(new { erreur = "Des paiements ou des remboursements ont été versés pour cet achat : annulez-les d'abord." });
            try
            {
                achat.Annuler(s.Motif, par, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }

            // Les entrées de stock de l'achat sont reprises par des mouvements inverses (l'historique garde les deux).
            var entrees = await db.MouvementsStock.Where(m => m.AchatId == id && m.Type == TypeMouvement.Achat).ToListAsync(ct);
            var produits = await db.Produits.Where(p => entrees.Select(m => m.ProduitId).Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
            foreach (var m in entrees)
                db.MouvementsStock.Add(MouvementStock.Appliquer(produits[m.ProduitId], TypeMouvement.AnnulationAchat, -m.Quantite, m.CoutUnitaire,
                    id, m.LigneAchatId, "Annulation de l'achat : " + achat.MotifAnnulation, par, maintenant));

            // L'argent n'est pas sorti de la caisse pour cet achat : sa dépense du jour disparaît.
            // Retirée par le même SaveChanges que le reste : si l'annulation est refusée, la caisse ne bouge pas.
            if (achat.DepenseId is { } depenseId && await db.Depenses.SingleOrDefaultAsync(d => d.Id == depenseId, ct) is { } depense)
                db.Depenses.Remove(depense);

            // Une demande de remboursement encore ouverte est close avec l'achat.
            if (await db.DemandesRemboursement.SingleOrDefaultAsync(d => d.AchatId == id && d.Statut != StatutRemboursement.Refusee, ct) is { } demande)
            {
                demande.Refuser("Achat annulé : " + achat.MotifAnnulation, par, maintenant);
                JournalFinancier.Ecrire(db, "Remboursement", demande.Id, id, "Close (achat annulé)", null, achat.MotifAnnulation, par, maintenant);
            }
            JournalFinancier.Ecrire(db, "Achat", id, id, "Annulation", new { achat.TotalTtc }, achat.MotifAnnulation, par, maintenant);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { erreur = "Le stock vient de changer : réessayez." });
            }
            return Results.NoContent();
        });

        return app;
    }

    private static async Task<IResult> CreerAsync(SaisieAchat s, IReadOnlyList<IFormFile> fichiers, AounAutoDbContext db, IStockageFactures stockage,
        TimeProvider horloge, AlerteRemboursement alerte, ClaimsPrincipal moi, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var par = CaisseEndpoints.IdDe(moi);
        var admin = moi.IsInRole(Roles.Admin);

        if (s.Date > aujourdhui)
            return Erreur("La date de l'achat ne peut pas être dans le futur.");
        if (s.Date < aujourdhui.AddYears(-2))
            return Erreur("Date trop ancienne : vérifiez l'année.");
        var categorie = await db.CategoriesProduit.AsNoTracking().SingleOrDefaultAsync(c => c.Id == s.CategorieId && c.Active, ct);
        if (categorie is null)
            return Erreur("Choisissez la catégorie de l'achat.");
        Domain.Achats.Fournisseur? fournisseur = null;
        if (s.FournisseurId is { } fid && (fournisseur = await db.Fournisseurs.AsNoTracking().SingleOrDefaultAsync(f => f.Id == fid, ct)) is null)
            return Erreur("Ce fournisseur n'existe pas.");
        if (s.PayePar == PayePar.Employe && (s.EmployeId is not { } eid || !await db.Employes.AnyAsync(e => e.Id == eid, ct)))
            return Erreur("Choisissez l'employé qui a payé.");
        if (s.MachineId is { } machineId && !await db.Machines.AnyAsync(m => m.Id == machineId, ct))
            return Erreur("Cette machine n'existe pas.");
        if (fichiers.Count > PieceJointe.MaximumParAchat)
            return Erreur($"{PieceJointe.MaximumParAchat} justificatifs au maximum par achat.");

        // Les lignes d'un produit prennent son nom si le libellé est vide.
        var lignes = s.Lignes ?? [];
        var idsProduits = lignes.Where(l => l.ProduitId is not null).Select(l => l.ProduitId!.Value).Distinct().ToList();
        var produits = await db.Produits.Where(p => idsProduits.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (produits.Count != idsProduits.Count || produits.Values.Any(p => !p.Actif))
            return Erreur("Un produit de la liste n'existe plus ou est désactivé.");

        Achat achat;
        try
        {
            achat = Achat.Creer(s.FournisseurId, s.Date, s.NumeroFacture, s.CategorieId,
                lignes.Select(l => new SaisieLigne(l.ProduitId, string.IsNullOrWhiteSpace(l.Libelle) && l.ProduitId is { } pid ? produits[pid].Nom : l.Libelle,
                    l.Quantite, l.PrixUnitaireHt, l.TauxTva, l.Remise)).ToList(),
                s.Timbre, s.TotalFacture, s.PayePar, s.EmployeId, s.ModePaiement, s.Paye, s.Note, par, maintenant);
        }
        catch (ArgumentException e)
        {
            return Erreur(e.Message);
        }

        achat.LierMachine(s.MachineId);

        // Doublons : même facture du même fournisseur (refus), ou même ticket sans numéro (confirmation).
        if (achat.NumeroFacture is { } numero && await db.Achats.AsNoTracking()
                .Where(a => a.FournisseurId == achat.FournisseurId && a.NumeroFacture == numero && a.Statut != StatutAchat.Annule)
                .Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct) is { } existant)
            return Results.Conflict(new { erreur = $"La facture {numero} de ce fournisseur est déjà enregistrée.", achatId = existant });
        if (achat.NumeroFacture is null && !s.ConfirmerDoublon && await db.Achats.AsNoTracking()
                .Where(a => a.FournisseurId == achat.FournisseurId && a.Date == achat.Date && a.TotalTtc == achat.TotalTtc && a.Statut != StatutAchat.Annule)
                .Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct) is { } semblable)
            return Results.Conflict(new
            {
                erreur = "Un achat du même jour, du même fournisseur et du même montant existe déjà. Est-ce bien un autre achat ?",
                achatId = semblable, confirmation = "doublon",
            });
        if (achat.ModePaiement is ModePaiement.EspecesCaisse or ModePaiement.EspecesHorsCaisse && achat.TotalTtc > Achat.SeuilEspeces && !s.ConfirmerEspeces)
            return Results.Conflict(new
            {
                erreur = $"Paiement en espèces de plus de {Achat.SeuilEspeces:0} DT : en Tunisie, il expose à une amende fiscale. Confirmez-vous ?",
                confirmation = "especes",
            });

        // Payé avec l'argent de la caisse : une dépense du jour, aux mêmes conditions que les dépenses de la caisse.
        if (achat.SortDeLaCaisse)
        {
            var fermee = await db.CloturesCaisse.AnyAsync(c => c.Jour == achat.Date, ct);
            if (!admin && !LectureCaisse.ModifiableParComptoir(achat.Date, fermee, maintenant))
                return Erreur("Payé avec la caisse d'un jour passé ou fermé : seul l'admin peut l'enregistrer ainsi. Choisissez un autre mode ou demandez à l'admin.");
            var libelle = "Achat" + (fournisseur is null ? "" : " " + fournisseur.Nom) + (achat.NumeroFacture is { } n ? " n° " + n : "");
            var depense = Depense.CreerPourAchat(achat.Date, libelle, achat.TotalTtc, categorie.ColonneCaisse, achat.Id, par, maintenant);
            db.Depenses.Add(depense);
            achat.LierDepense(depense.Id);
        }

        var lus = await LireFichiersAsync(fichiers, db, ct);
        if (lus.Erreur is { } erreurFichier)
            return erreurFichier;

        foreach (var ligne in achat.Lignes.Where(l => l.ProduitId is not null))
            db.MouvementsStock.Add(MouvementStock.Appliquer(produits[ligne.ProduitId!.Value], TypeMouvement.Achat, ligne.Quantite, ligne.CoutUnitaire,
                achat.Id, ligne.Id, null, par, maintenant));
        if (admin)
            achat.Valider(par, maintenant); // l'admin n'a pas à se valider lui-même
        db.Achats.Add(achat);
        JournalFinancier.Ecrire(db, "Achat", achat.Id, achat.Id, "Création",
            new { achat.TotalTtc, PayePar = achat.PayePar.ToString(), Mode = achat.ModePaiement.ToString(), achat.Paye, achat.NumeroFacture }, null, par, maintenant);

        // Payé de sa poche : la demande de remboursement part avec l'achat (case cochée par défaut dans l'appli).
        DemandeRemboursement? demande = null;
        if (achat.PayePar != PayePar.Garage && s.DemanderRemboursement)
        {
            demande = DemandeRemboursement.Creer(achat, null, null, par, maintenant);
            demande.Soumettre(par, maintenant);
            db.DemandesRemboursement.Add(demande);
            JournalFinancier.Ecrire(db, "Remboursement", demande.Id, achat.Id, "Demande envoyée", new { demande.MontantDemande }, null, par, maintenant);
        }

        var enregistres = await EnregistrerFichiersAsync(lus.Fichiers, achat.Id, stockage, maintenant, par, db, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            foreach (var f in enregistres) stockage.Supprimer(f);
            return Results.Conflict(new { erreur = "Le stock vient de changer : réessayez." });
        }
        catch (DbUpdateException)
        {
            // Index unique : la même facture ou le même fichier enregistré au même instant par quelqu'un d'autre.
            foreach (var f in enregistres) stockage.Supprimer(f);
            return Results.Conflict(new { erreur = "Cette facture ou ce justificatif vient d'être enregistré : vérifiez la liste des achats." });
        }
        catch
        {
            foreach (var f in enregistres) stockage.Supprimer(f);
            throw;
        }
        if (demande is not null)
            await alerte.PrevenirAdminAsync(demande, achat, moi, ct);
        return Results.Created($"/api/achats/{achat.Id}", new { achat.Id });
    }

    private sealed record FichierLu(byte[] Contenu, string Type, string Extension, string Empreinte);

    /// <summary>Lit et contrôle les fichiers : format réel (photo ou PDF), taille, doublon déjà en base ou dans l'envoi.</summary>
    private static async Task<(List<FichierLu> Fichiers, IResult? Erreur)> LireFichiersAsync(IReadOnlyList<IFormFile> fichiers, AounAutoDbContext db,
        CancellationToken ct)
    {
        var lus = new List<FichierLu>();
        foreach (var f in fichiers)
        {
            if (f.Length == 0)
                continue;
            if (f.Length > PieceJointe.TailleMaximum)
                return (lus, Erreur($"« {f.FileName} » est trop lourd (10 Mo au maximum)."));
            using var memoire = new MemoryStream((int)f.Length);
            await f.CopyToAsync(memoire, ct);
            var contenu = memoire.ToArray();
            if (FormatJustificatif.Detecter(contenu) is not var (type, extension))
                return (lus, Erreur($"« {f.FileName} » n'est ni une photo (JPEG, PNG, WebP) ni un PDF."));
            var empreinte = Convert.ToHexStringLower(SHA256.HashData(contenu));
            if (lus.Any(l => l.Empreinte == empreinte))
                continue; // le même fichier choisi deux fois
            if (await db.PiecesJointes.AsNoTracking().Where(p => p.Empreinte == empreinte).Select(p => (Guid?)p.AchatId).FirstOrDefaultAsync(ct) is { } autre)
                return (lus, Results.Conflict(new { erreur = $"« {f.FileName} » est déjà le justificatif d'un autre achat.", achatId = autre }));
            lus.Add(new FichierLu(contenu, type, extension, empreinte));
        }
        return (lus, null);
    }

    private static async Task<List<string>> EnregistrerFichiersAsync(List<FichierLu> lus, Guid achatId, IStockageFactures stockage, DateTimeOffset le,
        Guid par, AounAutoDbContext db, CancellationToken ct)
    {
        var enregistres = new List<string>();
        try
        {
            foreach (var l in lus)
            {
                var fichier = $"{le:yyyy-MM}/{Guid.NewGuid():N}.{l.Extension}";
                using var flux = new MemoryStream(l.Contenu);
                await stockage.EnregistrerAsync(fichier, flux, ct);
                enregistres.Add(fichier);
                db.PiecesJointes.Add(new PieceJointe
                {
                    Id = Guid.NewGuid(), AchatId = achatId, Fichier = fichier, TypeContenu = l.Type, Octets = l.Contenu.Length,
                    Empreinte = l.Empreinte, AjouteePar = par, AjouteeLe = le,
                });
            }
        }
        catch
        {
            foreach (var f in enregistres) stockage.Supprimer(f);
            throw;
        }
        return enregistres;
    }

    internal static async Task<bool> PeutVoirAsync(Achat achat, VerificationDroits droits, ClaimsPrincipal moi) =>
        achat.CreePar == CaisseEndpoints.IdDe(moi) || await droits.AAsync(moi, Modules.AchatsTous);

    private static async Task<AchatDto> DetailAsync(AounAutoDbContext db, Achat a, bool peutValider, CancellationToken ct)
    {
        var fournisseur = a.FournisseurId is { } fid ? await db.Fournisseurs.AsNoTracking().SingleOrDefaultAsync(f => f.Id == fid, ct) : null;
        var categorie = await db.CategoriesProduit.AsNoTracking().Where(c => c.Id == a.CategorieId).Select(c => c.Nom).SingleOrDefaultAsync(ct) ?? "?";
        var employe = a.EmployeId is { } eid ? await db.Employes.AsNoTracking().Where(e => e.Id == eid).Select(e => e.Nom).SingleOrDefaultAsync(ct) : null;
        var noms = await NomsAsync(db, new[] { a.CreePar, a.ValidePar ?? Guid.Empty, a.AnnulePar ?? Guid.Empty }, ct);
        var ids = a.Lignes.Where(l => l.ProduitId is not null).Select(l => l.ProduitId!.Value).ToList();
        var unites = await db.Produits.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Unite, ct);
        var pieces = await db.PiecesJointes.AsNoTracking().Where(p => p.AchatId == a.Id).OrderBy(p => p.AjouteeLe)
            .Select(p => new JustificatifDto(p.Id, p.TypeContenu, p.Octets, p.AjouteeLe)).ToListAsync(ct);
        return new AchatDto(a.Id, a.Date, a.FournisseurId, fournisseur?.Nom, fournisseur?.MatriculeFiscal, a.NumeroFacture, a.CategorieId, categorie,
            a.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneAchatDto(l.Id, l.ProduitId, l.Libelle, l.Quantite,
                l.ProduitId is { } pid && unites.TryGetValue(pid, out var u) ? u.ToString() : null, l.PrixUnitaireHt, l.TauxTva, l.Remise, l.TotalHt,
                l.TotalTva, l.TotalTtc)).ToList(),
            a.TotalHt, a.TotalTva, a.Timbre, a.TotalTtc, a.TotalFacture, a.Ecart, a.PayePar, employe, a.ModePaiement, a.Paye, a.Statut, a.Note,
            noms.GetValueOrDefault(a.CreePar, "?"), a.CreeLe, a.ValidePar is { } v ? noms.GetValueOrDefault(v) : null, a.ValideLe,
            a.AnnulePar is { } an ? noms.GetValueOrDefault(an) : null, a.AnnuleLe, a.MotifAnnulation, a.DepenseId, pieces,
            peutValider && a.Statut == StatutAchat.AValider, a.MachineId,
            a.MachineId is { } mid ? await db.Machines.AsNoTracking().Where(m => m.Id == mid).Select(m => m.Nom).SingleOrDefaultAsync(ct) : null);
    }

    internal static async Task<Dictionary<Guid, string>> NomsAsync(AounAutoDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var liste = ids.Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => liste.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NomAffiche, ct);
    }

    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
