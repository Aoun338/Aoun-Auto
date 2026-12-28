using AounAuto.Api.Achats;
using AounAuto.Api.Caisse;
using AounAuto.Infrastructure.Wallet;
using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Offres;
using AounAuto.Domain.Qualite;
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
    bool StockNonSorti = false, string? MessageNonLivre = null);

public sealed record NouveauPassage(string? Telephone, string? Nom, string? Immatriculation, string? Modele, string? Travaux, decimal? MontantTtc,
    TypePoste? Poste, int? DureeMinutes, int? CategorieVehiculeId = null, string? Couleur = null, int? ServiceId = null);

/// <summary>Nouvelle durée restante, à partir de maintenant.</summary>
public sealed record NouvelleDuree(int DureeMinutes);

/// <param name="Motif">Obligatoire pour remettre à l'atelier une voiture déjà annoncée prête.</param>
public sealed record ChangementEtape(EtapePassage Etape, decimal? MontantTtc, string? Motif = null);

/// <summary>Correction par l'admin d'une voiture déjà payée.</summary>
public sealed record CorrectionPassage(decimal MontantTtc, TypePoste Poste);

/// <summary>Voitures au garage : réception, avancement, « voiture prête » envoyé au client sur WhatsApp.</summary>
public static class AtelierEndpoints
{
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
            var bonIds = passages.Where(p => p.BonId != null).Select(p => p.BonId!.Value).ToList();
            var nomsAvantages = await db.Bons.AsNoTracking().Where(b => bonIds.Contains(b.Id))
                .Select(b => new { b.Id, b.Offre.Nom }).ToDictionaryAsync(b => b.Id, b => b.Nom, ct);
            // « Prête » acceptée par WhatsApp puis non livrée : le client ne sait rien, il faut l'appeler.
            var clientsPrets = passages.Where(p => p.Etape == EtapePassage.Prete).Select(p => p.ClientId).ToList();
            var echecs = (await (from m in db.Messages.AsNoTracking()
                                 join c in db.Conversations on m.ConversationId equals c.Id
                                 where m.EchecLivraison != null && clientsPrets.Contains(c.ClientId)
                                 orderby m.Le descending
                                 select new { c.ClientId, m.Le, m.EchecLivraison }).ToListAsync(ct)).ToLookup(m => m.ClientId);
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
                        MessageNonLivre = p.Etape == EtapePassage.Prete ? echecs[p.ClientId].FirstOrDefault(m => m.Le >= p.PreteLe)?.EchecLivraison : null });
            }
            return resultat;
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

            var garage = await db.ModulesGarageAsync(ct);
            if (n.Poste is not { } poste || !garage.Postes.Contains(poste))
                return Results.BadRequest(new { erreur = $"Choisissez le poste : {string.Join(", ", garage.Postes.Select(garage.NomPoste)).ToLowerInvariant()}." });
            if (n.DureeMinutes is not (>= 1 and <= DureeMaximum))
                return Results.BadRequest(new { erreur = "Indiquez la durée prévue en minutes (30 jours au maximum)." });

            if (n.CategorieVehiculeId is { } idCategorie && !await db.CategoriesVehicule.AnyAsync(c => c.Id == idCategorie && c.Actif, ct))
                return Results.BadRequest(new { erreur = "Catégorie de véhicule inconnue." });
            if (!CouleursVehicule.Existe(n.Couleur))
                return Results.BadRequest(new { erreur = "Couleur inconnue." });

            var maintenant = horloge.GetUtcNow();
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
                RendezVousId = await RendezVousDuJourAsync(db, client.Id, immatriculation, poste, maintenant, ct),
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
            FileMisesAJourWallet wallet, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var montant = Math.Round(c.MontantTtc, 3, MidpointRounding.AwayFromZero);
            // 0 DT seulement pour un passage offert par un avantage.
            var avant = await db.Passages.Where(p => p.Id == id).Select(p => new { p.BonId, p.MontantTtc, p.Poste }).SingleOrDefaultAsync(ct);
            var bonId = avant?.BonId;
            var offert = bonId is { } b && (await offres.OffreDuBonAsync(b, ct))?.Cadeau == TypeCadeau.PassageOffert;
            if (montant < 0 || (montant == 0 && !offert) || !Enum.IsDefined(c.Poste))
                return Results.BadRequest(new { erreur = "Indiquez un montant positif et le poste." });
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var corriges = await db.Passages.Where(p => p.Id == id && p.Etape == EtapePassage.Payee)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.MontantTtc, montant).SetProperty(x => x.Poste, c.Poste), ct);
            if (corriges != 1)
                return Results.BadRequest(new { erreur = "Seule une voiture payée se corrige ici." });
            await offres.ReevaluerAsync(id, ct);
            JournalFinancier.Ecrire(db, "Passage", id, null, "Voiture payée corrigée", new
            {
                MontantAvant = avant?.MontantTtc, Montant = montant, PosteAvant = avant?.Poste.ToString(), Poste = c.Poste.ToString(),
            }, null, CaisseEndpoints.IdDe(moi), horloge.GetUtcNow());
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            wallet.Signaler(await db.Passages.Where(p => p.Id == id).Select(p => p.ClientId).SingleAsync(ct));
            return Results.NoContent();
        }).RequireAuthorization("Admin"); // l'admin seulement ; le comptoir passe par une demande de correction

        groupe.MapPut("/{id:guid}/etape", async (Guid id, ChangementEtape changement, AounAutoDbContext db, ServiceEtapes etapes,
            ServiceOffres offres, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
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
            if (passage.Etape == EtapePassage.Payee)
            {
                if (changement.Etape == EtapePassage.Payee)
                    return Results.Ok(new { envoiWhatsApp = (string?)null }); // double clic : rien ne change
                // Seul l'admin peut annuler un paiement : la voiture redevient « prête », sans nouveau message au client.
                if (changement.Etape != EtapePassage.Prete || !moi.IsInRole(Roles.Admin))
                    return Results.BadRequest(new { erreur = "Une voiture payée ne change plus." });
                return Results.Ok(new { envoiWhatsApp = (string?)null, bonDejaUtilise = await etapes.AnnulerPaiementAsync(passage, moi, ct) });
            }

            if (changement.Etape == EtapePassage.Payee)
            {
                return await etapes.PayerAsync(passage, maintenant, moi, ct)
                    ? Results.Ok(new { envoiWhatsApp = (string?)null })
                    : Results.BadRequest(new { erreur = "La voiture doit être prête avant d'être payée." });
            }

            if (changement.Etape == EtapePassage.Prete && passage.Etape < EtapePassage.Prete
                && await db.Reglages.AnyAsync(r => r.ControleQualiteObligatoire, ct)
                && await db.ModuleActifAsync(Modules.Qualite, ct)
                && !await db.ControlesQualite.AnyAsync(c => c.PassageId == id && c.Statut == StatutControle.Valide, ct))
                return Results.Conflict(new { erreur = "Contrôle qualité à faire : la voiture ne peut être annoncée prête qu'après un contrôle réussi." });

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
                passage.MontantTtc = montant;
                return Results.Ok(new { envoiWhatsApp = await etapes.ApresPreteAsync(passage, offre?.Nom, maintenant, moi, ct) });
            }

            if (passage.Etape == EtapePassage.Prete)
            {
                // Le client a déjà reçu un prix : le changer ensuite demande un responsable et laisse une trace.
                if (!moi.IsInRole(Roles.Admin) && !moi.IsInRole(Roles.Gerant))
                    return Results.BadRequest(new { erreur = "La voiture est déjà annoncée au client : seul l'admin ou le gérant peut la remettre à l'atelier." });
                if (string.IsNullOrWhiteSpace(changement.Motif))
                    return Results.BadRequest(new { erreur = "Expliquez pourquoi la voiture revient à l'atelier." });
                return await etapes.RemettreALAtelierAsync(passage, changement.Etape, changement.Motif.Trim(), maintenant, moi, ct)
                    ? Results.Ok(new { envoiWhatsApp = (string?)null })
                    : Results.Conflict(new { erreur = "La voiture vient de changer d'étape : rechargez la page." });
            }

            passage.MontantTtc = montant;
            passage.MontantAvantRemise = avantRemise;
            passage.Etape = changement.Etape;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { envoiWhatsApp = (string?)null });
        });

        return app;
    }

    /// <summary>Rendez-vous validé du client pour aujourd'hui sur ce poste, si aucune voiture n'est encore arrivée pour lui.</summary>
    private static async Task<Guid?> RendezVousDuJourAsync(AounAutoDbContext db, Guid clientId, string immatriculation, TypePoste poste,
        DateTimeOffset maintenant, CancellationToken ct)
    {
        var debut = HeureTunisie.DebutJourUtc(HeureTunisie.Jour(maintenant));
        var fin = debut.AddDays(1);
        var candidats = await db.RendezVous.AsNoTracking()
            .Where(r => r.ClientId == clientId && r.Statut == StatutRdv.Valide && r.Debut >= debut && r.Debut < fin
                && !db.Passages.Any(p => p.RendezVousId == r.Id))
            .Select(r => new { r.Id, r.Debut, r.Immatriculation, r.Service.Categorie }).ToListAsync(ct);
        // Une autre plaque indiquée à la réservation = une autre voiture du même client.
        return candidats
            .Where(r => Postes.Pour(r.Categorie) == poste
                && (string.IsNullOrWhiteSpace(r.Immatriculation) || Plaque(r.Immatriculation) == Plaque(immatriculation)))
            .OrderBy(r => (r.Debut - maintenant).Duration()).Select(r => (Guid?)r.Id).FirstOrDefault();
    }

    private static string Plaque(string texte) => new(texte.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    private static PassageDto Dto(Passage p, DateTimeOffset maintenant, bool inspectee, string? avantage, int nombreAvantages) => new(p.Id,
        p.Client.Nom, p.Client.Telephone, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Travaux, p.Etape, p.MontantTtc, p.RecueLe, p.Poste,
        ServiceRendezVous.Format(p.FinPrevueLe), p.Etape < EtapePassage.Prete && p.FinPrevueLe <= maintenant,
        avantage, p.MontantAvantRemise, nombreAvantages,
        p.Vehicule.Categorie?.Nom, p.Vehicule.Categorie?.Silhouette, p.Vehicule.ModeleReference?.Photo, p.VehiculeId, inspectee,
        p.Vehicule.Couleur, p.Vehicule.ModeleVehiculeId, StockNonSorti: p.StockNonSorti);

}
