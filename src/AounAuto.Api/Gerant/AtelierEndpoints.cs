using AounAuto.Infrastructure.Wallet;
using System.Globalization;
using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Offres;
using AounAuto.Domain.Qualite;
using AounAuto.Api.Travail;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record PassageDto(
    Guid Id, string? Client, string Telephone, string Immatriculation, string? Modele, string Travaux,
    EtapePassage Etape, decimal? MontantTtc, DateTimeOffset RecueLe, TypePoste Poste, string FinPrevue, bool EnRetard,
    string? Avantage = null, decimal? MontantAvantRemise = null, int NombreAvantages = 0,
    string? CategorieVehicule = null, string? Silhouette = null, string? Photo = null, Guid VehiculeId = default, bool Inspectee = false,
    string? Couleur = null, int? ModeleId = null, StatutControle? Controle = null, string? ControlePar = null,
    int EtapesFaites = 0, int EtapesTotal = 0, List<SignalementDto>? Blocages = null);

public sealed record NouveauPassage(string? Telephone, string? Nom, string? Immatriculation, string? Modele, string? Travaux, decimal? MontantTtc,
    TypePoste? Poste, int? DureeMinutes, int? CategorieVehiculeId = null, string? Couleur = null, int? ServiceId = null,
    DateOnly? ControleTechniqueLe = null, DateOnly? AssuranceLe = null);

public sealed record PapiersConnusDto(DateOnly? ControleTechniqueLe, DateOnly? AssuranceLe);

/// <summary>Nouvelle durée restante, à partir de maintenant.</summary>
public sealed record NouvelleDuree(int DureeMinutes);

public sealed record ChangementEtape(EtapePassage Etape, decimal? MontantTtc, string? MotifException = null);

/// <summary>Correction par l'admin d'une voiture déjà payée.</summary>
public sealed record CorrectionPassage(decimal MontantTtc, TypePoste Poste);

/// <summary>Voitures au garage : réception, avancement, « voiture prête » envoyé au client sur WhatsApp.</summary>
public static class AtelierEndpoints
{
    /// <summary>Modèle Meta à faire valider : « Bonjour {{1}}, votre voiture {{2}} est prête. Montant : {{3}} DT. »</summary>
    public const string ModeleVoiturePrete = "voiture_prete";

    /// <summary>30 jours.</summary>
    private const int DureeMaximum = 30 * 24 * 60;

    public static IEndpointRouteBuilder MapAtelier(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/passages").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Atelier)).WithTags("Atelier");

        groupe.MapGet("", async (AounAutoDbContext db, ServiceOffres offres, TimeProvider horloge, CancellationToken ct) =>
        {
            // Les voitures payées restent visibles jusqu'à minuit, heure de Tunis.
            var debutJour = HeureTunisie.DebutJourUtc(HeureTunisie.Jour(horloge.GetUtcNow()));
            var passages = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule).ThenInclude(v => v!.Categorie).Include(p => p.Vehicule).ThenInclude(v => v!.ModeleReference)
                .Where(p => p.Etape != EtapePassage.Payee || p.PayeeLe >= debutJour)
                .ToListAsync(ct);
            var ids = passages.Select(p => p.Id).ToList();
            var inspectes = (await db.Inspections.Where(i => ids.Contains(i.PassageId)).Select(i => i.PassageId).ToListAsync(ct)).ToHashSet();
            var controles = await db.ControlesQualite.AsNoTracking().Where(c => ids.Contains(c.PassageId))
                .Select(c => new { c.PassageId, c.Statut, c.ControlePar }).ToDictionaryAsync(c => c.PassageId, ct);
            var etapes = await db.LignesTravail.AsNoTracking().Where(l => ids.Contains(l.PassageId)).GroupBy(l => l.PassageId)
                .Select(g => new { g.Key, Total = g.Count(), Faites = g.Count(l => l.Statut != StatutLigne.AFaire) }).ToDictionaryAsync(g => g.Key, ct);
            var blocages = (await db.Signalements.AsNoTracking().Where(s => ids.Contains(s.PassageId)).OrderBy(s => s.Le).ToListAsync(ct)).ToLookup(s => s.PassageId);
            var bonIds = passages.Where(p => p.BonId != null).Select(p => p.BonId!.Value).ToList();
            var nomsAvantages = await db.Bons.AsNoTracking().Where(b => bonIds.Contains(b.Id))
                .Select(b => new { b.Id, b.Offre.Nom }).ToDictionaryAsync(b => b.Id, b => b.Nom, ct);
            var resultat = new List<PassageDto>();
            foreach (var p in passages.OrderBy(p => p.Etape).ThenBy(p => p.RecueLe))
            {
                // Avantages proposés seulement tant qu'on peut encore en poser un.
                var nombre = p.BonId is null && p.Etape is EtapePassage.Recue or EtapePassage.EnCours
                    ? (await offres.AvantagesAsync(p.ClientId, p.Poste, ct)).Count
                    : 0;
                var controle = controles.GetValueOrDefault(p.Id);
                resultat.Add(Dto(p, horloge.GetUtcNow(), inspectes.Contains(p.Id), p.BonId is { } b ? nomsAvantages.GetValueOrDefault(b) : null, nombre)
                    with { Controle = controle?.Statut, ControlePar = controle?.Statut == StatutControle.Valide ? controle.ControlePar : null,
                        EtapesFaites = etapes.GetValueOrDefault(p.Id)?.Faites ?? 0, EtapesTotal = etapes.GetValueOrDefault(p.Id)?.Total ?? 0,
                        Blocages = blocages[p.Id].Select(FichesTravail.Dto).ToList() });
            }
            return resultat;
        });

        // Dates déjà données pour cette voiture : le formulaire les remplit, le comptoir n'a pas à les redemander.
        groupe.MapGet("/papiers", async (string telephone, string immatriculation, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var jour = HeureTunisie.Jour(horloge.GetUtcNow());
            var plaque = immatriculation.Trim().ToUpperInvariant();
            var v = !NumeroTelephone.TryNormaliser(telephone, out var numero) ? null
                : await db.Vehicules.AsNoTracking().SingleOrDefaultAsync(x => x.Client.Telephone == numero && x.Immatriculation == plaque, ct);
            return new PapiersConnusDto(v?.ControleTechniqueLe >= jour ? v.ControleTechniqueLe : null, v?.AssuranceLe >= jour ? v.AssuranceLe : null);
        });

        groupe.MapPost("", async (NouveauPassage n, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(n.Telephone, out var telephone))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            if (string.IsNullOrWhiteSpace(n.Immatriculation) || string.IsNullOrWhiteSpace(n.Travaux))
                return Results.BadRequest(new { erreur = "L'immatriculation et les travaux sont obligatoires." });
            if (n.MontantTtc < 0)
                return Results.BadRequest(new { erreur = "Le montant ne peut pas être négatif." });
            // Longueurs des colonnes : au-delà, la base refusait et l'écran recevait une erreur 500 sans explication.
            if (n.Immatriculation.Trim().Length > 30 || n.Modele?.Trim().Length > 100 || n.Nom?.Trim().Length > 200 || n.Travaux.Trim().Length > 500)
                return Results.BadRequest(new { erreur = "Texte trop long : immatriculation 30 caractères, modèle 100, nom 200, travaux 500 au maximum." });

            if (n.Poste is not { } poste || !Enum.IsDefined(poste))
                return Results.BadRequest(new { erreur = "Choisissez le poste : lavage, detailing ou mécanique." });
            if (n.DureeMinutes is not (>= 1 and <= DureeMaximum))
                return Results.BadRequest(new { erreur = "Indiquez la durée prévue en minutes (30 jours au maximum)." });

            if (n.CategorieVehiculeId is { } idCategorie && !await db.CategoriesVehicule.AnyAsync(c => c.Id == idCategorie && c.Actif, ct))
                return Results.BadRequest(new { erreur = "Catégorie de véhicule inconnue." });
            if (!CouleursVehicule.Existe(n.Couleur))
                return Results.BadRequest(new { erreur = "Couleur inconnue." });

            var maintenant = horloge.GetUtcNow();
            if (!Papiers.DateValide(n.ControleTechniqueLe, HeureTunisie.Jour(maintenant)) || !Papiers.DateValide(n.AssuranceLe, HeureTunisie.Jour(maintenant)))
                return Results.BadRequest(new { erreur = $"Contrôle technique et assurance : donnez la prochaine date, dans les {Papiers.AnneesMaximum} ans, ou laissez vide." });
            var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
            {
                client = new Client { Telephone = telephone, Nom = Nettoyer(n.Nom), CreeLe = maintenant };
                db.Clients.Add(client);
            }
            else if (client.Nom is null)
            {
                client.Nom = Nettoyer(n.Nom);
            }

            var immatriculation = n.Immatriculation.Trim().ToUpperInvariant();
            var vehicule = await db.Vehicules.SingleOrDefaultAsync(v => v.ClientId == client.Id && v.Immatriculation == immatriculation, ct);
            if (vehicule is null)
            {
                vehicule = new Vehicule { Client = client, Immatriculation = immatriculation, Modele = Nettoyer(n.Modele) };
                db.Vehicules.Add(vehicule);
            }
            // Modèle de référence reconnu (photo d'illustration) ; sa catégorie sert si le comptoir n'en choisit pas.
            if (vehicule.ModeleVehiculeId is null
                && ReconnaissanceModele.Trouver(vehicule.Modele, await db.ModelesVehicule.AsNoTracking().ToListAsync(ct)) is { } reference)
            {
                vehicule.ModeleVehiculeId = reference.Id;
                vehicule.CategorieVehiculeId ??= reference.CategorieVehiculeId;
            }
            if (n.CategorieVehiculeId is not null)
                vehicule.CategorieVehiculeId = n.CategorieVehiculeId;
            if (n.Couleur is not null)
                vehicule.Couleur = n.Couleur;
            // Vide = rien de nouveau : la date déjà connue reste. Une nouvelle date vaut accord pour être prévenu, même après un ancien « STOP ».
            if ((n.ControleTechniqueLe is { } controle && controle != vehicule.ControleTechniqueLe) || (n.AssuranceLe is { } assurance && assurance != vehicule.AssuranceLe))
                client.RefuseRappels = false;
            vehicule.ControleTechniqueLe = n.ControleTechniqueLe ?? vehicule.ControleTechniqueLe;
            vehicule.AssuranceLe = n.AssuranceLe ?? vehicule.AssuranceLe;

            var passage = new Passage
            {
                Client = client,
                Vehicule = vehicule,
                Travaux = n.Travaux.Trim(),
                // Service du catalogue (s'il existe encore) : sa fiche de consommation sert quand la voiture est prête.
                ServiceId = n.ServiceId is { } sid && await db.Services.AnyAsync(s => s.Id == sid, ct) ? sid : null,
                MontantTtc = n.MontantTtc,
                Poste = poste,
                RecueLe = maintenant,
                FinPrevueLe = maintenant.AddMinutes(n.DureeMinutes.Value),
            };
            db.Passages.Add(passage);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/gerant/passages/{passage.Id}", new { passage.Id });
        });

        groupe.MapPut("/{id:guid}/fin-prevue", async (Guid id, NouvelleDuree n, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (n.DureeMinutes is not (>= 1 and <= DureeMaximum))
                return Results.BadRequest(new { erreur = "Indiquez la durée restante en minutes (30 jours au maximum)." });
            var fin = horloge.GetUtcNow().AddMinutes(n.DureeMinutes);
            var modifies = await db.Passages
                .Where(p => p.Id == id && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.FinPrevueLe, fin), ct);
            return modifies == 0 ? Results.NotFound() : Results.NoContent();
        });

        groupe.MapPut("/{id:guid}/correction", async (Guid id, CorrectionPassage c, AounAutoDbContext db, ServiceOffres offres,
            FileMisesAJourWallet wallet, CancellationToken ct) =>
        {
            var montant = Math.Round(c.MontantTtc, 3, MidpointRounding.AwayFromZero);
            // 0 DT seulement pour un passage offert par un avantage.
            var bonId = await db.Passages.Where(p => p.Id == id).Select(p => p.BonId).SingleOrDefaultAsync(ct);
            var offert = bonId is { } b && (await offres.OffreDuBonAsync(b, ct))?.Cadeau == TypeCadeau.PassageOffert;
            if (montant < 0 || (montant == 0 && !offert) || !Enum.IsDefined(c.Poste))
                return Results.BadRequest(new { erreur = "Indiquez un montant positif et le poste." });
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var corriges = await db.Passages.Where(p => p.Id == id && p.Etape == EtapePassage.Payee)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.MontantTtc, montant).SetProperty(x => x.Poste, c.Poste), ct);
            if (corriges != 1)
                return Results.BadRequest(new { erreur = "Seule une voiture payée se corrige ici." });
            await offres.ReevaluerAsync(id, ct);
            await transaction.CommitAsync(ct);
            wallet.Signaler(await db.Passages.Where(p => p.Id == id).Select(p => p.ClientId).SingleAsync(ct));
            return Results.NoContent();
        }).RequireAuthorization("Admin"); // l'admin seulement ; le comptoir passe par une demande de correction

        groupe.MapPut("/{id:guid}/etape", async (Guid id, ChangementEtape changement, AounAutoDbContext db, MessagesClient messages,
            ServiceOffres offres, Achats.ServiceConsommation consommation, ILoggerFactory journaux, TimeProvider horloge, ClaimsPrincipal moi,
            FileMisesAJourWallet wallet, ServiceDroits droits, CancellationToken ct) =>
        {
            if (!Enum.IsDefined(changement.Etape))
                return Results.BadRequest(new { erreur = "Étape inconnue." });
            var passage = await db.Passages.Include(p => p.Client).Include(p => p.Vehicule).ThenInclude(v => v!.Categorie).Include(p => p.Vehicule).ThenInclude(v => v!.ModeleReference).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null)
                return Results.NotFound();
            if (changement.MontantTtc <= 0)
                return Results.BadRequest(new { erreur = "Le montant doit être positif." });
            // Une fois « prête » annoncée au client, le montant ne change plus : le client a déjà reçu ce prix.
            // Avec un avantage, l'écran renvoie le prix normal (avant remise) : c'est lui qu'on compare.
            var montantSaisi = passage.BonId is not null ? passage.MontantAvantRemise : passage.MontantTtc;
            if (changement.MontantTtc is { } nouveau && nouveau != montantSaisi && passage.Etape >= EtapePassage.Prete)
                return Results.BadRequest(new { erreur = "Le montant a déjà été annoncé au client ; il ne peut plus être modifié ici." });
            var montant = changement.MontantTtc ?? passage.MontantTtc;
            var avantRemise = passage.MontantAvantRemise;
            var offre = passage.BonId is { } bonId ? await offres.OffreDuBonAsync(bonId, ct) : null;
            // Avec un avantage, le montant saisi est celui d'avant la remise : la remise est recalculée.
            if (offre is not null && changement.MontantTtc is { } nouveauAvant && passage.Etape < EtapePassage.Prete)
            {
                avantRemise = nouveauAvant;
                montant = ReglesOffres.MontantApres(offre.Cadeau, offre.Pourcentage, nouveauAvant);
            }
            if (changement.Etape == EtapePassage.Prete && montant is null)
                return Results.BadRequest(new { erreur = "Indiquez le montant avant d'annoncer la voiture prête." });
            if (changement.Etape == EtapePassage.Prete && passage.Etape < EtapePassage.Prete && montant == 0
                && offre?.Cadeau != TypeCadeau.PassageOffert)
                return Results.BadRequest(new { erreur = "Un montant de 0 DT n'est possible qu'avec un passage offert." });

            var maintenant = horloge.GetUtcNow();
            ExceptionAtelier? exception = null;
            if (passage.Etape == EtapePassage.Payee)
            {
                if (changement.Etape == EtapePassage.Payee)
                    return Results.Ok(new { envoiWhatsApp = (string?)null }); // double clic : rien ne change
                // Seul l'admin peut annuler un paiement : la voiture redevient « prête », sans nouveau message au client.
                if (changement.Etape != EtapePassage.Prete || !moi.IsInRole(Roles.Admin))
                    return Results.BadRequest(new { erreur = "Une voiture payée ne change plus." });
                await using var annulation = await db.Database.BeginTransactionAsync(ct);
                var annulee = await db.Passages.Where(p => p.Id == id && p.Etape == EtapePassage.Payee)
                    .ExecuteUpdateAsync(p => p
                        .SetProperty(x => x.Etape, EtapePassage.Prete)
                        .SetProperty(x => x.PayeeLe, (DateTimeOffset?)null), ct);
                // Les bons gagnés par ce paiement disparaissent ; un bon déjà utilisé reste (l'admin est prévenu).
                var bonDejaUtilise = annulee == 1 && await offres.RetirerBonsNesDuPassageAsync(id, ct);
                await annulation.CommitAsync(ct);
                wallet.Signaler(passage.ClientId); // tampons repris : la carte du téléphone suit
                return Results.Ok(new { envoiWhatsApp = (string?)null, bonDejaUtilise });
            }

            if (changement.Etape == EtapePassage.Payee)
            {
                // En une seule requête SQL : un double clic ne réécrit pas l'heure du paiement.
                await using var paiement = await db.Database.BeginTransactionAsync(ct);
                var payee = await db.Passages
                    .Where(p => p.Id == id && p.Etape == EtapePassage.Prete)
                    .ExecuteUpdateAsync(p => p
                        .SetProperty(x => x.Etape, EtapePassage.Payee)
                        .SetProperty(x => x.PayeeLe, maintenant), ct);
                if (payee == 0 && passage.Etape != EtapePassage.Prete)
                    return Results.BadRequest(new { erreur = "La voiture doit être prête avant d'être payée." });
                if (payee == 1)
                    await offres.AttribuerApresPaiementAsync(id, ct); // tampons et bons gagnés, dans la même transaction
                await paiement.CommitAsync(ct);
                if (payee == 1)
                    wallet.Signaler(passage.ClientId); // nouveau tampon : la carte du téléphone suit
                return Results.Ok(new { envoiWhatsApp = (string?)null });
            }

            if (changement.Etape == EtapePassage.Prete && passage.Etape < EtapePassage.Prete
                && await db.Reglages.AnyAsync(r => r.ControleQualiteObligatoire, ct)
                && !await db.ControlesQualite.AnyAsync(c => c.PassageId == id && c.Statut == StatutControle.Valide, ct))
            {
                // Personne ne doit rester bloqué : un responsable peut passer outre, avec un motif que l'admin retrouve dans le suivi.
                if (string.IsNullOrWhiteSpace(changement.MotifException))
                    return Results.Conflict(new { erreur = "Contrôle qualité à faire : la voiture ne peut être annoncée prête qu'après un contrôle réussi." });
                if (!await droits.EstResponsableAsync(moi, ct))
                    return Results.Conflict(new { erreur = "Seul un responsable (admin, gérant ou remplaçant) peut annoncer une voiture sans contrôle." });
                try
                {
                    exception = ExceptionAtelier.Creer(id, changement.MotifException, moi.FindFirstValue("name"), maintenant);
                }
                catch (ArgumentException e)
                {
                    return Results.BadRequest(new { erreur = e.Message });
                }
            }

            if (changement.Etape == EtapePassage.Prete)
            {
                // Passage à « prête » en une seule requête SQL : un double clic n'envoie qu'un message.
                var annonce = await db.Passages
                    .Where(p => p.Id == id && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
                    .ExecuteUpdateAsync(p => p
                        .SetProperty(x => x.Etape, EtapePassage.Prete)
                        .SetProperty(x => x.MontantTtc, montant)
                        .SetProperty(x => x.MontantAvantRemise, avantRemise)
                        .SetProperty(x => x.PreteLe, maintenant), ct);
                if (annonce == 0)
                    return Results.Ok(new { envoiWhatsApp = (string?)null }); // déjà annoncée
                if (exception is not null)
                {
                    db.ExceptionsAtelier.Add(exception);
                    await db.SaveChangesAsync(ct);
                }
                await SortirConsommationAsync(id, db, consommation, journaux, maintenant, moi, ct);
                passage.MontantTtc = montant;
                return Results.Ok(new { envoiWhatsApp = await AnnoncerVoiturePreteAsync(passage, offre?.Nom, db, messages, ct) });
            }

            passage.MontantTtc = montant;
            passage.MontantAvantRemise = avantRemise;
            passage.Etape = changement.Etape;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { envoiWhatsApp = (string?)null });
        });

        return app;
    }

    private static async Task<string> AnnoncerVoiturePreteAsync(Passage passage, string? avantage, AounAutoDbContext db, MessagesClient messages,
        CancellationToken ct)
    {
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var nom = passage.Client.Nom ?? "cher client";
        var immatriculation = passage.Vehicule.Immatriculation;
        var montant = passage.MontantTtc!.Value.ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',');
        return await messages.PrevenirAsync(passage.Client,
            // Le modèle Meta reste à 3 paramètres : le nom de l'avantage n'apparaît que dans le texte libre (fenêtre de 24 h).
            $"Bonjour {nom}, votre voiture {immatriculation} est prête. Montant : {montant} DT"
            + (avantage is null ? "" : $" (avantage : {avantage})") + $". À tout à l'heure chez {nomGarage} !",
            ModeleVoiturePrete, [nom, immatriculation, montant], AuteurMessage.Gerant, ct);
    }

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    private static PassageDto Dto(Passage p, DateTimeOffset maintenant, bool inspectee, string? avantage, int nombreAvantages) => new(p.Id,
        p.Client.Nom, p.Client.Telephone, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Travaux, p.Etape, p.MontantTtc, p.RecueLe, p.Poste,
        ServiceRendezVous.Format(p.FinPrevueLe), p.Etape < EtapePassage.Prete && p.FinPrevueLe <= maintenant,
        avantage, p.MontantAvantRemise, nombreAvantages,
        p.Vehicule.Categorie?.Nom, p.Vehicule.Categorie?.Silhouette, p.Vehicule.ModeleReference?.Photo, p.VehiculeId, inspectee,
        p.Vehicule.Couleur, p.Vehicule.ModeleVehiculeId);

    /// <summary>
    /// Voiture prête : les produits de la fiche de consommation de son service sortent du stock (si le réglage est actif).
    /// Un souci de stock n'empêche jamais d'annoncer la voiture : il est noté dans les journaux.
    /// </summary>
    private static async Task SortirConsommationAsync(Guid passageId, AounAutoDbContext db, Achats.ServiceConsommation consommation,
        ILoggerFactory journaux, DateTimeOffset maintenant, ClaimsPrincipal moi, CancellationToken ct)
    {
        if (!await db.Reglages.AnyAsync(r => r.ConsommationAutomatique, ct))
            return;
        try
        {
            if (await consommation.AppliquerAsync(passageId, Caisse.CaisseEndpoints.IdDe(moi), maintenant, ct) > 0)
                await db.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is DbUpdateException or ArgumentException)
        {
            db.ChangeTracker.Clear();
            journaux.CreateLogger("Consommation").LogWarning(e, "Fiche de consommation non appliquée à la voiture {Id}", passageId);
        }
    }

}
