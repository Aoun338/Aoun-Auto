using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

public sealed record FormuleDto(int ServiceId, string Nom, int DureeMinutes, bool DureeConnue, StatutTarif StatutPrix, decimal? PrixTtc);
public sealed record PrestationDto(string Cle, string Nom, string Description, string Photo, string Poste, bool Reservable, bool OptionsPossibles,
    List<FormuleDto> Formules);
/// <summary>Option du catalogue ; son prix n'est pas affiché dans l'appli, il est confirmé sur place.</summary>
public sealed record OptionReservationDto(int Id, string Nom);
public sealed record CatalogueReservationDto(int? CategorieVehiculeId, List<PrestationDto> Prestations, List<OptionReservationDto> Options);

public sealed record VehiculeClientDto(Guid Id, string Immatriculation, string? Modele, int? CategorieVehiculeId, string? Categorie,
    string? Silhouette, string? Photo);
public sealed record NouveauVehiculeClient(string? Immatriculation, string? Modele, int? CategorieVehiculeId);

public sealed record JourDisponibleDto(DateOnly Jour, bool Ferme, int Libres);
public sealed record CalendrierDto(int DureeMinutes, List<JourDisponibleDto> Jours);
public sealed record CreneauDto(DateTimeOffset Debut, bool Libre);
public sealed record JourneeDto(DateOnly Jour, int DureeMinutes, List<CreneauDto> Creneaux);

/// <summary>Le client n'envoie jamais de prix : le serveur le recalcule depuis la grille.</summary>
public sealed record DemandeReservation(int ServiceId, DateTimeOffset Debut, Guid? VehiculeId, int? ModeleVehiculeId, string? Vehicule,
    int? CategorieVehiculeId, int[]? Options, int? Annee = null, string? Immatriculation = null, string? TelephoneContact = null,
    string? Commentaire = null);
public sealed record ReservationDto(Guid Id, StatutRdv Statut, string Service, DateTimeOffset Debut, DateTimeOffset Fin, string? Vehicule,
    string? Categorie, StatutTarif? StatutPrix, decimal? PrixTtc, string? Options, int? Annee = null, string? Immatriculation = null,
    string? TelephoneContact = null, string? Commentaire = null);

/// <summary>
/// Réservation en ligne : prestations et prix par catégorie (public), véhicules, créneaux réels et demande de rendez-vous
/// (client connecté). La demande suit le même chemin que WhatsApp : le gérant la valide, le client est prévenu sur WhatsApp.
/// </summary>
public static class ReservationEndpoints
{
    public const int VehiculeMaximum = 100;
    public const int CommentaireMaximum = 500;
    public const int AnneeMinimum = 1950;

    public static IEndpointRouteBuilder MapReservation(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/prestations", async (int? categorieId, AounAutoDbContext db, CancellationToken ct) =>
            Results.Ok(await CatalogueAsync(db, categorieId, ct))).WithTags("Réservation");

        var groupe = app.MapGroup("/api/client").RequireAuthorization("Client").WithTags("Réservation");

        groupe.MapGet("/vehicules", async (ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
        {
            var telephone = EspaceClientEndpoints.Telephone(moi);
            return Results.Ok(await db.Vehicules.AsNoTracking().Where(v => v.Client.Telephone == telephone)
                .OrderBy(v => v.Immatriculation).Select(VehiculeVersDto).ToListAsync(ct));
        });

        groupe.MapPost("/vehicules", async (NouveauVehiculeClient n, ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
        {
            var telephone = EspaceClientEndpoints.Telephone(moi);
            var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var immatriculation = NettoyerImmatriculation(n.Immatriculation);
            if (immatriculation.Length is 0 or > 30)
                return Results.BadRequest(new { erreur = "Indiquez l'immatriculation (30 caractères au maximum)." });
            var modele = string.IsNullOrWhiteSpace(n.Modele) ? null : n.Modele.Trim();
            if (modele?.Length > VehiculeMaximum)
                return Results.BadRequest(new { erreur = "Modèle trop long." });
            if (await db.Vehicules.AnyAsync(v => v.ClientId == client.Id && v.Immatriculation == immatriculation, ct))
                return Results.Conflict(new { erreur = "Ce véhicule est déjà enregistré." });
            if (n.CategorieVehiculeId is { } id && !await db.CategoriesVehicule.AnyAsync(c => c.Id == id && c.Actif, ct))
                return Results.BadRequest(new { erreur = "Catégorie inconnue." });

            var vehicule = new Vehicule { ClientId = client.Id, Immatriculation = immatriculation, Modele = modele, CategorieVehiculeId = n.CategorieVehiculeId };
            if (ReconnaissanceModele.Trouver(modele, await db.ModelesVehicule.AsNoTracking().ToListAsync(ct)) is { } reference)
            {
                vehicule.ModeleVehiculeId = reference.Id;
                vehicule.CategorieVehiculeId ??= reference.CategorieVehiculeId;
            }
            db.Vehicules.Add(vehicule);
            await db.SaveChangesAsync(ct);
            var dto = await db.Vehicules.AsNoTracking().Where(v => v.Id == vehicule.Id).Select(VehiculeVersDto).SingleAsync(ct);
            return Results.Created($"/api/client/vehicules/{vehicule.Id}", dto);
        });

        groupe.MapGet("/disponibilites", async (int serviceId, DateOnly? du, ServiceRendezVous rdv, CancellationToken ct) =>
        {
            if (await rdv.ServiceReservableAsync(serviceId, ct) is not { } service)
                return Results.BadRequest(new { erreur = "Prestation non réservable en ligne." });
            var aujourdhui = rdv.Aujourdhui;
            var premier = du is { } d && d > aujourdhui ? d : aujourdhui;
            var dernier = aujourdhui.AddDays(CalculCreneaux.JoursMaximum);
            var jours = premier > dernier ? 0 : dernier.DayNumber - premier.DayNumber + 1;
            var disponibilites = await rdv.DisponibilitesAsync(service, premier, jours, ct);
            return Results.Ok(new CalendrierDto((int)ServiceRendezVous.DureeDe(service).TotalMinutes,
                disponibilites.Select(j => new JourDisponibleDto(j.Jour, j.Ferme, j.Libres)).ToList()));
        });

        groupe.MapGet("/creneaux", async (int serviceId, DateOnly jour, ServiceRendezVous rdv, CancellationToken ct) =>
        {
            if (await rdv.ServiceReservableAsync(serviceId, ct) is not { } service)
                return Results.BadRequest(new { erreur = "Prestation non réservable en ligne." });
            var creneaux = await rdv.JourneeAsync(service, jour, ct);
            return Results.Ok(new JourneeDto(jour, (int)ServiceRendezVous.DureeDe(service).TotalMinutes,
                creneaux.Select(c => new CreneauDto(HeureTunisie.De(c.Debut), c.Libre)).ToList()));
        });

        groupe.MapGet("/reservations", async (ClaimsPrincipal moi, AounAutoDbContext db, ServiceRendezVous rdv, CancellationToken ct) =>
        {
            var telephone = EspaceClientEndpoints.Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var categories = await db.CategoriesVehicule.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nom, ct);
            return Results.Ok((await rdv.DuClientAsync(client.Id, ct)).Select(r => VersDto(r, categories)).ToList());
        });

        groupe.MapPost("/reservations", async (DemandeReservation d, ClaimsPrincipal moi, AounAutoDbContext db, ServiceRendezVous rdv,
            CancellationToken ct) =>
        {
            var telephone = EspaceClientEndpoints.Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            if (await rdv.ServiceReservableAsync(d.ServiceId, ct) is not { } service)
                return Results.BadRequest(new { erreur = "Cette prestation n'est pas encore réservable en ligne : contactez le garage sur WhatsApp." });
            if (Complements(d, rdv.Aujourdhui) is not { } complements)
                return Results.BadRequest(new { erreur = ErreurComplements(d, rdv.Aujourdhui) });

            // Véhicule : un des siens, un modèle de référence, ou décrit à la main.
            string description;
            int? categorieId;
            Guid? vehiculeId = null;
            if (d.VehiculeId is { } idVehicule)
            {
                var vehicule = await db.Vehicules.AsNoTracking().SingleOrDefaultAsync(v => v.Id == idVehicule && v.ClientId == client.Id, ct);
                if (vehicule is null)
                    return Results.BadRequest(new { erreur = "Véhicule inconnu." });
                (vehiculeId, description, categorieId) = (vehicule.Id, vehicule.Modele ?? vehicule.Immatriculation, vehicule.CategorieVehiculeId ?? d.CategorieVehiculeId);
                complements = complements with { Immatriculation = complements.Immatriculation ?? vehicule.Immatriculation };
            }
            else if (d.ModeleVehiculeId is { } idModele)
            {
                var modele = await db.ModelesVehicule.AsNoTracking().SingleOrDefaultAsync(m => m.Id == idModele, ct);
                if (modele is null)
                    return Results.BadRequest(new { erreur = "Modèle inconnu." });
                (description, categorieId) = (modele.NomComplet, modele.CategorieVehiculeId);
            }
            else
            {
                var texte = d.Vehicule?.Trim();
                if (string.IsNullOrEmpty(texte) || texte.Length > VehiculeMaximum)
                    return Results.BadRequest(new { erreur = "Indiquez votre véhicule (marque et modèle)." });
                var reference = ReconnaissanceModele.Trouver(texte, await db.ModelesVehicule.AsNoTracking().ToListAsync(ct));
                (description, categorieId) = (texte, d.CategorieVehiculeId ?? reference?.CategorieVehiculeId);
            }
            var categorie = categorieId is { } c ? await db.CategoriesVehicule.AsNoTracking().SingleOrDefaultAsync(x => x.Id == c && x.Actif, ct) : null;
            if (categorieId is not null && categorie is null)
                return Results.BadRequest(new { erreur = "Catégorie inconnue." });

            // Options : seulement celles du catalogue que le client peut choisir, à confirmer sur place.
            var options = new List<string>();
            if (d.Options is { Length: > 0 } ids)
            {
                if (!PermetOptions(service))
                    return Results.BadRequest(new { erreur = "Pas d'option pour cette prestation." });
                var choisies = await db.Options.AsNoTracking().Where(o => ids.Contains(o.Id) && o.Actif && o.PourcentageSupplement == null)
                    .OrderBy(o => o.Ordre).Select(o => o.Nom).ToListAsync(ct);
                if (choisies.Count != ids.Distinct().Count())
                    return Results.BadRequest(new { erreur = "Option inconnue." });
                options = choisies;
            }

            var tarifs = await db.Tarifs.AsNoTracking().Where(t => t.ServiceId == service.Id).ToListAsync(ct);
            var prix = GrilleTarifaire.Calculer(service, categorie, tarifs);
            var resultat = await rdv.DemanderEnLigneAsync(client.Id, service, d.Debut, demande =>
            {
                demande.Origine = OrigineRdv.Application;
                demande.VehiculeId = vehiculeId;
                demande.VehiculeDescription = description;
                demande.CategorieVehiculeId = categorie?.Id;
                demande.StatutPrixAnnonce = prix.Statut;
                demande.PrixAnnonceTtc = prix.PrixTtc;
                demande.Options = options.Count == 0 ? null : string.Join(" ; ", options);
                demande.AnneeVehicule = complements.Annee;
                demande.Immatriculation = complements.Immatriculation;
                demande.TelephoneContact = complements.TelephoneContact;
                demande.Commentaire = complements.Commentaire;
            }, ct);
            if (resultat.CreneauIndisponible)
                return Results.Conflict(new { erreur = "Ce créneau vient d'être pris : choisissez-en un autre." });
            if (resultat.Id is not { } id)
                return Results.BadRequest(new { erreur = resultat.Erreur });

            var enregistree = await db.RendezVous.AsNoTracking().Include(r => r.Service).SingleAsync(r => r.Id == id, ct);
            var noms = await db.CategoriesVehicule.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nom, ct);
            return Results.Created($"/api/client/reservations/{id}", VersDto(enregistree, noms));
        });

        return app;
    }

    private static bool PermetOptions(Service service) => service.Categorie is Categorie.Lavage or Categorie.Detailing;

    /// <summary>Année, immatriculation, numéro à appeler et commentaire, nettoyés ; null si une valeur est refusée.</summary>
    internal sealed record ComplementsDemande(int? Annee, string? Immatriculation, string? TelephoneContact, string? Commentaire);

    internal static ComplementsDemande? Complements(DemandeReservation d, DateOnly aujourdhui) =>
        ErreurComplements(d, aujourdhui) is not null ? null : new ComplementsDemande(
            d.Annee,
            NettoyerImmatriculation(d.Immatriculation) is { Length: > 0 } immat ? immat : null,
            string.IsNullOrWhiteSpace(d.TelephoneContact) ? null : NumeroTelephone.TryNormaliser(d.TelephoneContact, out var e164) ? e164 : null,
            string.IsNullOrWhiteSpace(d.Commentaire) ? null : d.Commentaire.Trim());

    internal static string? ErreurComplements(DemandeReservation d, DateOnly aujourdhui)
    {
        if (d.Annee is { } annee && (annee < AnneeMinimum || annee > aujourdhui.Year + 1))
            return $"Année du véhicule invalide (entre {AnneeMinimum} et {aujourdhui.Year + 1}).";
        if (NettoyerImmatriculation(d.Immatriculation).Length > 30)
            return "Immatriculation trop longue (30 caractères au maximum).";
        if (!string.IsNullOrWhiteSpace(d.TelephoneContact) && !NumeroTelephone.TryNormaliser(d.TelephoneContact, out _))
            return "Numéro de téléphone invalide : 8 chiffres tunisiens (ex. 22 123 456).";
        if (d.Commentaire?.Trim().Length > CommentaireMaximum)
            return $"Commentaire trop long ({CommentaireMaximum} caractères au maximum).";
        return null;
    }

    private static string NettoyerImmatriculation(string? saisie) =>
        string.Join(' ', (saisie ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static readonly System.Linq.Expressions.Expression<Func<Vehicule, VehiculeClientDto>> VehiculeVersDto = v =>
        new VehiculeClientDto(v.Id, v.Immatriculation, v.Modele, v.CategorieVehiculeId,
            v.Categorie == null ? null : v.Categorie.Nom, v.Categorie == null ? null : v.Categorie.Silhouette,
            v.ModeleReference == null ? null : v.ModeleReference.Photo);

    private static ReservationDto VersDto(DemandeRdv r, Dictionary<int, string> categories) =>
        new(r.Id, r.Statut, r.Service.Nom, HeureTunisie.De(r.Debut), HeureTunisie.De(r.Fin), r.VehiculeDescription,
            r.CategorieVehiculeId is { } c && categories.TryGetValue(c, out var nom) ? nom : null, r.StatutPrixAnnonce, r.PrixAnnonceTtc, r.Options,
            r.AnneeVehicule, r.Immatriculation, r.TelephoneContact, r.Commentaire);

    public static async Task<CatalogueReservationDto> CatalogueAsync(AounAutoDbContext db, int? categorieId, CancellationToken ct)
    {
        var categorie = categorieId is { } id ? await db.CategoriesVehicule.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) : null;
        var garage = await db.ModulesGarageAsync(ct);
        var enLigne = garage.Actif(Modules.RendezVous);
        var rattaches = await db.Services.AsNoTracking().Where(s => s.PrestationCle != null)
            .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre).ToListAsync(ct);
        var services = rattaches.Where(s => s.Actif && garage.Categories.Contains(s.Categorie)).ToList();
        // Une prestation dont l'activité est éteinte n'est pas « bientôt en ligne » : elle n'existe pas dans ce garage.
        var horsGarage = rattaches.GroupBy(s => s.PrestationCle).Where(g => g.All(s => !garage.Categories.Contains(s.Categorie)))
            .Select(g => g.Key).ToHashSet();
        var tarifs = await db.Tarifs.AsNoTracking().ToListAsync(ct);
        var prestations = Prestations.Toutes.Where(p => !horsGarage.Contains(p.Cle)).OrderBy(p => p.Ordre).Select(p =>
        {
            var formules = services.Where(s => s.PrestationCle == p.Cle).Select(s =>
            {
                var prix = GrilleTarifaire.Calculer(s, categorie, tarifs);
                return new FormuleDto(s.Id, s.Nom, (int)ServiceRendezVous.DureeDe(s).TotalMinutes, s.DureeMinutes is not null, prix.Statut, prix.PrixTtc);
            }).ToList();
            var famille = services.FirstOrDefault(s => s.PrestationCle == p.Cle);
            return new PrestationDto(p.Cle, p.Nom, p.Description, p.Photo, famille is null ? "" : famille.Categorie.ToString(),
                enLigne && formules.Count > 0, famille is not null && PermetOptions(famille), formules);
        }).ToList();
        var options = await db.Options.AsNoTracking().Where(o => o.Actif && o.PourcentageSupplement == null).OrderBy(o => o.Ordre)
            .Select(o => new OptionReservationDto(o.Id, o.Nom)).ToListAsync(ct);
        return new CatalogueReservationDto(categorie?.Id, prestations, options);
    }
}
