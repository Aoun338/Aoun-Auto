using System.Security.Claims;
using AounAuto.Api.Achats;
using AounAuto.Api.Caisse;
using AounAuto.Api.Comptes;
using AounAuto.Api.Equipe;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Reparations;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Reparations;

public sealed record SaisieDevis(string? Diagnostic, List<SaisieLigneDevis>? Lignes, bool Soumettre = false);
public sealed record SaisieValidation(int? ValiditeJours);
public sealed record SaisieReponse(bool Accepte, string? Motif);
public sealed record TarifsDevis(decimal TauxMainOeuvreHoraire, decimal MargePieces);
public sealed record PieceDemandee(Guid? ProduitId, string? Libelle, decimal Quantite);
public sealed record DemandeDevis(string? Diagnostic, decimal? Heures, List<PieceDemandee>? Pieces);

public sealed record LigneDevisDto(Guid Id, TypeLigneDevis Type, Guid? ProduitId, string Libelle, decimal Quantite, decimal? PrixUnitaire, decimal Total);

public sealed record DevisResumeDto(Guid Id, int Numero, Guid PassageId, string Immatriculation, string? Modele, string? Client, StatutDevis Statut,
    bool Expire, decimal Total, string CreePar, DateTimeOffset CreeLe, DateOnly? ValableJusquau, DateTimeOffset? ReponduLe, string? ARevoir);

/// <param name="Lien">Lien du client (à recopier si WhatsApp n'est pas parti), tant que le devis attend sa réponse.</param>
public sealed record DevisDto(DevisResumeDto Resume, string Telephone, string Travaux, EtapePassage Etape, string Diagnostic, List<LigneDevisDto> Lignes,
    string? ValidePar, DateTimeOffset? ValideLe, string? EnvoiWhatsApp, string? Lien, string? ReponseNoteePar, string? Motif, bool PeutValider);

public sealed record VoitureDevisDto(Guid PassageId, string Immatriculation, string? Modele, string? Client, string Travaux, EtapePassage Etape,
    List<DevisResumeDto> Devis);

public sealed record ProduitDevisDto(Guid Id, string Nom, string? Reference, UniteProduit Unite, decimal Quantite, decimal? Prix, OriginePrix Origine);

/// <summary>De quoi remplir un devis : les pièces du stock avec leur prix proposé et le taux horaire (null tant qu'il n'est pas confirmé).</summary>
public sealed record AideDevisDto(List<ProduitDevisDto> Produits, decimal? HeureMainOeuvre, bool TarifsConfirmes);

public sealed record ReglageDevisDto(decimal TauxMainOeuvreHoraire, decimal MargePieces, DateTimeOffset? ConfirmesLe);

public sealed record PieceChoixDto(Guid Id, string Nom, string? Reference, UniteProduit Unite, decimal Quantite);
public sealed record LigneDemandeDto(TypeLigneDevis Type, string Libelle, decimal Quantite);
public sealed record DevisPosteDto(int Numero, StatutDevis Statut, string Diagnostic, List<LigneDemandeDto> Lignes);
public sealed record DemandeDevisDto(Guid PassageId, string Immatriculation, string? Modele, string Travaux, List<DevisPosteDto> Devis,
    List<PieceChoixDto> Pieces, bool PeutDemander);

public sealed record DevisClientDto(int Numero, StatutDevis Statut, bool Expire, string Garage, string? TelephoneGarage, string Immatriculation,
    string? Modele, string Diagnostic, List<LigneDevisDto> Lignes, decimal Total, DateOnly ValableJusquau, DateTimeOffset? ReponduLe);

/// <summary>
/// Devis des réparations : le mécanicien écrit son diagnostic, l'équipe chiffre, le propriétaire valide et le devis part au client,
/// qui accepte ou refuse avec son lien. Les prix sont ceux que paie le client, sans détail de TVA (la société n'existe pas encore).
/// </summary>
public static class DevisEndpoints
{
    public static IEndpointRouteBuilder MapDevis(this IEndpointRouteBuilder app)
    {
        var preparer = app.MapGroup("/api/devis").RequireAuthorization(AccesModuleHandler.Politique(Modules.Devis)).WithTags("Devis");

        preparer.MapGet("", async (AounAutoDbContext db, ServiceDevis service, CancellationToken ct) =>
        {
            // Ce qui attend quelqu'un, puis les 100 derniers terminés.
            var ouverts = await db.Devis.AsNoTracking().Where(d => d.Statut == StatutDevis.APreparer || d.Statut == StatutDevis.AValider
                || d.Statut == StatutDevis.Envoye).OrderBy(d => d.CreeLe).ToListAsync(ct);
            var clos = await db.Devis.AsNoTracking().Where(d => d.Statut == StatutDevis.Accepte || d.Statut == StatutDevis.Refuse
                || d.Statut == StatutDevis.Annule).OrderByDescending(d => d.ReponduLe ?? d.CreeLe).Take(100).ToListAsync(ct);
            return await ResumesAsync(db, [.. ouverts, .. clos], service.Aujourdhui, ct);
        });

        preparer.MapGet("/aide", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var produits = await db.Produits.AsNoTracking().Where(p => p.Actif).OrderBy(p => p.Nom).ToListAsync(ct);
            return new AideDevisDto(produits.Select(p =>
            {
                var (prix, origine) = PrixConseilles.Piece(p, reglages);
                return new ProduitDevisDto(p.Id, p.Nom, p.Reference, p.Unite, p.Quantite, prix, origine);
            }).ToList(), PrixConseilles.HeureMainOeuvre(reglages), reglages.TarifsDevisConfirmesLe is not null);
        });

        preparer.MapGet("/voitures/{passageId:guid}", async (Guid passageId, AounAutoDbContext db, ServiceDevis service, CancellationToken ct) =>
        {
            var p = await db.Passages.AsNoTracking().Include(x => x.Client).Include(x => x.Vehicule).SingleOrDefaultAsync(x => x.Id == passageId, ct);
            if (p is null)
                return Results.NotFound();
            var devis = await db.Devis.AsNoTracking().Where(d => d.PassageId == passageId).OrderByDescending(d => d.Numero).ToListAsync(ct);
            return Results.Ok(new VoitureDevisDto(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Client.Nom, p.Travaux, p.Etape,
                await ResumesAsync(db, devis, service.Aujourdhui, ct)));
        });

        preparer.MapPost("/voitures/{passageId:guid}", async (Guid passageId, SaisieDevis s, AounAutoDbContext db, ServiceDevis service,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (await ALAtelierAsync(db, passageId, ct) is { } refus)
                return refus;
            if (await ErreurProduitsAsync(db, s.Lignes, ct) is { } erreur)
                return Erreur(erreur);
            var maintenant = horloge.GetUtcNow();
            Devis devis;
            try
            {
                devis = Devis.Creer(passageId, s.Diagnostic, s.Lignes ?? [], NomDe(moi), maintenant);
                if (s.Soumettre)
                    devis.Soumettre(maintenant);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.Devis.Add(devis);
            Journal(db, devis, "Création", null, moi, maintenant);
            await db.SaveChangesAsync(ct);
            if (s.Soumettre)
                await service.PrevenirAValiderAsync(devis, moi, ct);
            return Results.Created($"/api/devis/{devis.Id}", new { devis.Id });
        });

        preparer.MapGet("/{id:guid}", async (Guid id, AounAutoDbContext db, ServiceDevis service, VerificationDroits droits, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var d = await db.Devis.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (d is null)
                return Results.NotFound();
            var p = await db.Passages.AsNoTracking().Include(x => x.Client).SingleAsync(x => x.Id == d.PassageId, ct);
            return Results.Ok(new DevisDto((await ResumesAsync(db, [d], service.Aujourdhui, ct))[0], p.Client.Telephone, p.Travaux, p.Etape,
                d.Diagnostic, Lignes(d), d.ValidePar, d.ValideLe, d.EnvoiWhatsApp,
                d is { Statut: StatutDevis.Envoye, Jeton: { } jeton } ? service.Lien(jeton) : null, d.ReponseNoteePar, d.Motif,
                await droits.AAsync(moi, Modules.DevisValider)));
        });

        preparer.MapPut("/{id:guid}", (Guid id, SaisieDevis s, AounAutoDbContext db, ServiceDevis service, ClaimsPrincipal moi, TimeProvider horloge,
            CancellationToken ct) => ChangerAsync(id, db, async devis =>
        {
            if (await ErreurProduitsAsync(db, s.Lignes, ct) is { } erreur)
                throw new ArgumentException(erreur);
            var maintenant = horloge.GetUtcNow();
            devis.Modifier(s.Diagnostic, s.Lignes ?? []);
            if (s.Soumettre)
                devis.Soumettre(maintenant);
            // Même si seules les lignes changent, la version du devis avance : une validation faite au même moment est refusée.
            db.Entry(devis).Property(d => d.Statut).IsModified = true;
            Journal(db, devis, "Modification", null, moi, maintenant);
        }, devis => s.Soumettre ? service.PrevenirAValiderAsync(devis, moi, ct) : Task.CompletedTask, ct));

        // Accord donné de vive voix (au comptoir ou au téléphone) : l'équipe le note à son nom.
        preparer.MapPost("/{id:guid}/reponse", async (Guid id, SaisieReponse s, AounAutoDbContext db, ServiceDevis service, ClaimsPrincipal moi,
            TimeProvider horloge, CancellationToken ct) =>
            await RepondreAsync(await db.Devis.SingleOrDefaultAsync(d => d.Id == id, ct), s, NomDe(moi), CaisseEndpoints.IdDe(moi), db, service, horloge, ct)
                ?? Results.NoContent());

        preparer.MapPost("/{id:guid}/reprendre", (Guid id, AounAutoDbContext db, ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct) =>
            ChangerAsync(id, db, devis =>
            {
                devis.Reprendre();
                Journal(db, devis, "Reprise", null, moi, horloge.GetUtcNow());
                return Task.CompletedTask;
            }, null, ct));

        preparer.MapPost("/{id:guid}/annuler", async (Guid id, SaisieMotif s, AounAutoDbContext db, ServiceDevis service, VerificationDroits droits,
            ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct) =>
        {
            var devis = await db.Devis.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (devis is null)
                return Results.NotFound();
            // Un devis accepté engage le garage : seul celui qui valide les devis peut l'annuler, et tant que la voiture est à l'atelier.
            if (devis.Statut == StatutDevis.Accepte)
            {
                if (!await droits.AAsync(moi, Modules.DevisValider))
                    return Erreur("Ce devis est accepté par le client : seul le propriétaire peut l'annuler.");
                if (await ALAtelierAsync(db, devis.PassageId, ct) is not null)
                    return Erreur("Cette voiture est déjà annoncée prête : le devis accepté ne s'annule plus.");
            }
            try
            {
                devis.Annuler(s.Motif);
                Journal(db, devis, "Annulation", devis.Motif, moi, horloge.GetUtcNow());
                await service.SauverAvecMontantAsync(devis, ct);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflit();
            }
            return Results.NoContent();
        });

        var valider = app.MapGroup("/api/devis").RequireAuthorization(AccesModuleHandler.Politique(Modules.Devis),
            AccesModuleHandler.Politique(Modules.DevisValider)).WithTags("Devis");

        // Valider = engager le prix et l'envoyer au client, en une fois.
        valider.MapPost("/{id:guid}/valider", async (Guid id, SaisieValidation s, AounAutoDbContext db, ServiceDevis service, ClaimsPrincipal moi,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var devis = await db.Devis.Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == id, ct);
            if (devis is null)
                return Results.NotFound();
            if (await ALAtelierAsync(db, devis.PassageId, ct) is { } refus)
                return refus;
            var maintenant = horloge.GetUtcNow();
            return await EnvoyerAsync(devis, "Validation et envoi", () =>
                devis.Valider(s.ValiditeJours ?? Devis.ValiditeParDefaut, NomDe(moi), service.Aujourdhui, maintenant), db, service, moi, maintenant, ct);
        });

        // Message non parti, ou devis expiré : même lien, nouvelle date de fin.
        valider.MapPost("/{id:guid}/renvoyer", async (Guid id, SaisieValidation s, AounAutoDbContext db, ServiceDevis service, ClaimsPrincipal moi,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var devis = await db.Devis.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (devis is null)
                return Results.NotFound();
            if (await ALAtelierAsync(db, devis.PassageId, ct) is { } refus)
                return refus;
            return await EnvoyerAsync(devis, "Renvoi au client", () =>
                devis.Prolonger(s.ValiditeJours ?? Devis.ValiditeParDefaut, service.Aujourdhui), db, service, moi, horloge.GetUtcNow(), ct);
        });

        valider.MapPost("/{id:guid}/a-revoir", (Guid id, SaisieMotif s, AounAutoDbContext db, ClaimsPrincipal moi, TimeProvider horloge,
            CancellationToken ct) => ChangerAsync(id, db, devis =>
        {
            devis.RenvoyerACorriger(s.Motif);
            Journal(db, devis, "Renvoyé à corriger", devis.ARevoir, moi, horloge.GetUtcNow());
            return Task.CompletedTask;
        }, null, ct));

        // Taux horaire et marge : proposés dans les devis seulement après cette confirmation.
        app.MapGet("/api/devis/tarifs", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.Reglages.AsNoTracking().Select(r => new ReglageDevisDto(r.TauxMainOeuvreHoraire, r.MargePieces, r.TarifsDevisConfirmesLe))
                .SingleAsync(ct)).RequireAuthorization("Admin").WithTags("Devis");

        app.MapPut("/api/devis/tarifs", async (TarifsDevis t, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (t.TauxMainOeuvreHoraire is <= 0 or > 10_000 || t.MargePieces is < 0 or > 1000)
                return Erreur("Indiquez un taux horaire positif et une marge de 0 % ou plus.");
            var maintenant = horloge.GetUtcNow();
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.TauxMainOeuvreHoraire, Arrondi.Dinars(t.TauxMainOeuvreHoraire))
                .SetProperty(x => x.MargePieces, Arrondi.Dinars(t.MargePieces)).SetProperty(x => x.TarifsDevisConfirmesLe, maintenant), ct);
            return Results.NoContent();
        }).RequireAuthorization("Admin").WithTags("Devis");

        MapPosteDevis(app);
        MapClientDevis(app);
        return app;
    }

    /// <summary>Le mécanicien, depuis son poste : diagnostic et pièces à prévoir. Ni prix, ni nom du client.</summary>
    private static void MapPosteDevis(IEndpointRouteBuilder app)
    {
        var poste = app.MapGroup("/api/poste/voitures/{id:guid}/devis")
            .RequireAuthorization(AccesModuleHandler.Politique(Modules.DevisDemander)).WithTags("Devis");

        poste.MapGet("", async (Guid id, AounAutoDbContext db, ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            var p = await db.Passages.AsNoTracking().Include(x => x.Vehicule).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (p is null || !droits.Postes.Contains(p.Poste))
                return Results.NotFound();
            var devis = await db.Devis.AsNoTracking().Include(d => d.Lignes).Where(d => d.PassageId == id && d.Statut != StatutDevis.Annule)
                .OrderByDescending(d => d.Numero).ToListAsync(ct);
            return Results.Ok(new DemandeDevisDto(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Travaux,
                devis.Select(d => new DevisPosteDto(d.Numero, d.Statut, d.Diagnostic,
                    d.Lignes.OrderBy(l => l.Ordre).Select(l => new LigneDemandeDto(l.Type, l.Libelle, l.Quantite)).ToList())).ToList(),
                await db.Produits.AsNoTracking().Where(x => x.Actif).OrderBy(x => x.Nom)
                    .Select(x => new PieceChoixDto(x.Id, x.Nom, x.Reference, x.Unite, x.Quantite)).ToListAsync(ct),
                droits.PeutAgir && p.Etape is EtapePassage.Recue or EtapePassage.EnCours && devis.All(d => !d.Modifiable)));
        });

        poste.MapPost("", async (Guid id, DemandeDevis s, AounAutoDbContext db, ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            if (!droits.PeutAgir)
                return Results.Forbid();
            var poste = await db.Passages.Where(p => p.Id == id).Select(p => (Domain.Garage.TypePoste?)p.Poste).SingleOrDefaultAsync(ct);
            if (poste is null || !droits.Postes.Contains(poste.Value))
                return Results.NotFound();
            if (await ALAtelierAsync(db, id, ct) is { } refus)
                return refus;
            if (await db.Devis.AnyAsync(d => d.PassageId == id && (d.Statut == StatutDevis.APreparer || d.Statut == StatutDevis.AValider), ct))
                return Results.Conflict(new { erreur = "Un devis est déjà en préparation pour cette voiture." });

            var pieces = s.Pieces ?? [];
            var ids = pieces.Where(p => p.ProduitId is not null).Select(p => p.ProduitId!.Value).Distinct().ToList();
            var produits = await db.Produits.AsNoTracking().Where(p => ids.Contains(p.Id) && p.Actif).ToDictionaryAsync(p => p.Id, ct);
            if (produits.Count != ids.Count)
                return Erreur("Une pièce n'existe plus dans le stock.");
            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            // Les prix connus sont déjà remplis pour celui qui chiffre ; le mécanicien ne les voit pas.
            var lignes = pieces.Select(p => p.ProduitId is { } pid
                ? new SaisieLigneDevis(TypeLigneDevis.Piece, pid, produits[pid].Nom, p.Quantite, PrixConseilles.Piece(produits[pid], reglages).Prix)
                : new SaisieLigneDevis(TypeLigneDevis.Piece, null, p.Libelle, p.Quantite, null)).ToList();
            if (s.Heures is { } heures && heures != 0)
                lignes.Add(new SaisieLigneDevis(TypeLigneDevis.MainOeuvre, null, "Main-d'œuvre", heures, PrixConseilles.HeureMainOeuvre(reglages)));
            var maintenant = horloge.GetUtcNow();
            Devis devis;
            try
            {
                devis = Devis.Creer(id, s.Diagnostic, lignes, NomDe(moi), maintenant);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.Devis.Add(devis);
            Journal(db, devis, "Demande du poste", null, moi, maintenant);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/devis/{devis.Id}", new { devis.Id });
        });
    }

    /// <summary>
    /// Le client, avec le lien reçu sur WhatsApp : la clé secrète (128 bits) suffit, sans compte. Lire ne change rien (WhatsApp ouvre
    /// les liens pour les prévisualiser) ; seule la réponse, envoyée par un bouton, compte.
    /// </summary>
    private static void MapClientDevis(IEndpointRouteBuilder app)
    {
        var client = app.MapGroup("/api/devis-client/{jeton:length(32)}").WithTags("Devis");

        client.MapGet("", async (string jeton, AounAutoDbContext db, ServiceDevis service, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var d = await db.Devis.AsNoTracking().Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Jeton == jeton, ct);
            return d is null ? Introuvable() : Results.Ok(await VersClientAsync(db, d, service.Aujourdhui, ct));
        });

        client.MapPost("/reponse", async (string jeton, SaisieReponse s, AounAutoDbContext db, ServiceDevis service, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var devis = await db.Devis.Include(x => x.Lignes).SingleOrDefaultAsync(x => x.Jeton == jeton, ct);
            if (devis is null)
                return Introuvable();
            // Double appui sur le même bouton : la réponse est déjà notée.
            if (devis.Statut != (s.Accepte ? StatutDevis.Accepte : StatutDevis.Refuse)
                && await RepondreAsync(devis, s, null, Guid.Empty, db, service, horloge, ct) is { } erreur)
                return erreur;
            return Results.Ok(await VersClientAsync(db, devis, service.Aujourdhui, ct));
        });

        static IResult Introuvable() =>
            Results.NotFound(new { erreur = "Ce lien n'est plus valable : le garage a peut-être envoyé un nouveau devis." });
    }

    private static async Task<DevisClientDto> VersClientAsync(AounAutoDbContext db, Devis d, DateOnly aujourdhui, CancellationToken ct)
    {
        var garage = await db.Reglages.AsNoTracking().Select(r => new { r.Nom, r.Telephone }).SingleAsync(ct);
        var v = await db.Passages.AsNoTracking().Where(p => p.Id == d.PassageId).Select(p => new { p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Etape })
            .SingleAsync(ct);
        return new DevisClientDto(d.Numero, d.Statut,
            // Travaux déjà terminés : il n'y a plus rien à accepter, même si la date court encore.
            d.Expire(aujourdhui) || (d.Statut == StatutDevis.Envoye && v.Etape >= EtapePassage.Prete), garage.Nom, garage.Telephone, v.Immatriculation, v.Modele, d.Diagnostic,
            Lignes(d), d.Total, d.ValableJusquau!.Value, d.ReponduLe);
    }

    /// <summary>Note la réponse, reporte le total accepté sur la voiture, prévient le propriétaire. null = c'est fait.</summary>
    private static async Task<IResult?> RepondreAsync(Devis? devis, SaisieReponse s, string? noteePar, Guid par, AounAutoDbContext db,
        ServiceDevis service, TimeProvider horloge, CancellationToken ct)
    {
        if (devis is null)
            return Results.NotFound();
        if (s.Accepte && await ALAtelierAsync(db, devis.PassageId, ct) is { } refus)
            return refus;
        var maintenant = horloge.GetUtcNow();
        try
        {
            devis.Repondre(s.Accepte, s.Motif, noteePar, service.Aujourdhui, maintenant);
            JournalFinancier.Ecrire(db, "Devis", devis.Id, null, (s.Accepte ? "Accepté" : "Refusé") + (noteePar is null ? " par le client" : " (noté au garage)"),
                new { devis.Numero, devis.Total }, devis.Motif, par, maintenant);
            await service.SauverAvecMontantAsync(devis, ct);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return Results.Conflict(new { erreur = e.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflit();
        }
        if (noteePar is null)
            await service.PrevenirReponseAsync(devis, ct);
        return null;
    }

    private static async Task<IResult> EnvoyerAsync(Devis devis, string action, Action changer, AounAutoDbContext db, ServiceDevis service,
        ClaimsPrincipal moi, DateTimeOffset maintenant, CancellationToken ct)
    {
        try
        {
            changer();
            Journal(db, devis, action, null, moi, maintenant);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return Erreur(e.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflit();
        }
        return Results.Ok(new { envoiWhatsApp = await service.EnvoyerAuClientAsync(devis, ct) });
    }

    private static async Task<IResult> ChangerAsync(Guid id, AounAutoDbContext db, Func<Devis, Task> changer, Func<Devis, Task>? ensuite, CancellationToken ct)
    {
        var devis = await db.Devis.Include(d => d.Lignes).SingleOrDefaultAsync(d => d.Id == id, ct);
        if (devis is null)
            return Results.NotFound();
        try
        {
            await changer(devis);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return Erreur(e.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflit();
        }
        if (ensuite is not null)
            await ensuite(devis);
        return Results.NoContent();
    }

    /// <summary>null = la voiture est à l'atelier (reçue ou en cours) ; sinon la réponse à renvoyer.</summary>
    private static async Task<IResult?> ALAtelierAsync(AounAutoDbContext db, Guid passageId, CancellationToken ct) =>
        await db.Passages.Where(p => p.Id == passageId).Select(p => (EtapePassage?)p.Etape).SingleOrDefaultAsync(ct) switch
        {
            null => Results.NotFound(),
            EtapePassage.Recue or EtapePassage.EnCours => null,
            _ => Results.Conflict(new { erreur = "Les travaux de cette voiture sont terminés : son devis ne change plus." }),
        };

    private static async Task<string?> ErreurProduitsAsync(AounAutoDbContext db, List<SaisieLigneDevis>? lignes, CancellationToken ct)
    {
        var ids = (lignes ?? []).Where(l => l is { Type: TypeLigneDevis.Piece, ProduitId: not null }).Select(l => l.ProduitId!.Value).Distinct().ToList();
        return await db.Produits.CountAsync(p => ids.Contains(p.Id), ct) == ids.Count ? null : "Une pièce n'existe plus dans le stock.";
    }

    private static async Task<List<DevisResumeDto>> ResumesAsync(AounAutoDbContext db, IReadOnlyList<Devis> devis, DateOnly aujourdhui, CancellationToken ct)
    {
        var ids = devis.Select(d => d.PassageId).Distinct().ToList();
        var voitures = await db.Passages.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Client.Nom }).ToDictionaryAsync(p => p.Id, ct);
        return devis.Select(d =>
        {
            var v = voitures[d.PassageId];
            return new DevisResumeDto(d.Id, d.Numero, d.PassageId, v.Immatriculation, v.Modele, v.Nom, d.Statut, d.Expire(aujourdhui), d.Total,
                d.CreePar, d.CreeLe, d.ValableJusquau, d.ReponduLe, d.ARevoir);
        }).ToList();
    }

    private static List<LigneDevisDto> Lignes(Devis d) => d.Lignes.OrderBy(l => l.Ordre)
        .Select(l => new LigneDevisDto(l.Id, l.Type, l.ProduitId, l.Libelle, l.Quantite, l.PrixUnitaire, l.Total)).ToList();

    private static void Journal(AounAutoDbContext db, Devis d, string action, string? motif, ClaimsPrincipal moi, DateTimeOffset le) =>
        JournalFinancier.Ecrire(db, "Devis", d.Id, null, action, new { d.Numero, d.Total }, motif, CaisseEndpoints.IdDe(moi), le);

    private static string NomDe(ClaimsPrincipal moi) => moi.Identity?.Name ?? "L'équipe";
    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
    private static IResult Conflit() => Results.Conflict(new { erreur = "Ce devis vient de changer : rechargez la page." });
}
