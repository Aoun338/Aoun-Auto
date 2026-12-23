using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Reparations;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

public sealed record NomClient(string? Nom);
public sealed record VoitureEnCoursDto(string Immatriculation, EtapePassage Etape, DateTimeOffset FinPrevueLe, decimal? Montant);
public sealed record VisiteDto(DateTimeOffset PayeeLe, TypePoste Poste, decimal Montant, string? Avantage);
public sealed record AccueilClientDto(string Nom, List<CarteDto> Cartes, List<AvantageDto> Avantages, List<VoitureEnCoursDto> EnCours,
    List<VisiteDto> Visites, List<DevisEnAttenteDto> Devis);

/// <summary>Devis qui attend la réponse du client ; <paramref name="Jeton"/> ouvre sa page.</summary>
public sealed record DevisEnAttenteDto(string Jeton, string Immatriculation, decimal Total, DateOnly ValableJusquau);
public sealed record ProfilDto(string Nom, string Telephone, DateOnly? DateNaissance, bool AccepteOffres);
public sealed record ModificationProfil(DateOnly? DateNaissance, bool AccepteOffres);

/// <summary>Espace du client : chaque route ne lit et n'écrit que la fiche du numéro porté par le jeton.</summary>
public static class EspaceClientEndpoints
{
    public const int NomMaximum = 60;
    public const int NombreVisites = 20;
    private static readonly DateOnly NaissanceMinimum = new(1920, 1, 1);

    public static IEndpointRouteBuilder MapEspaceClient(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/client").RequireAuthorization("Client").WithTags("Espace client");

        groupe.MapPut("/nom", async (NomClient n, ClaimsPrincipal moi, AounAutoDbContext db, UserManager<Utilisateur> utilisateurs,
            EmetteurJeton emetteur, CancellationToken ct) =>
        {
            var nom = n.Nom?.Trim();
            if (string.IsNullOrEmpty(nom) || nom.Length > NomMaximum)
                return Results.BadRequest(new { erreur = $"Indiquez votre prénom ({NomMaximum} caractères au maximum)." });
            var telephone = Telephone(moi);
            var utilisateur = await utilisateurs.FindByNameAsync(telephone);
            if (utilisateur is null)
                return Results.NotFound();
            await db.Clients.Where(c => c.Telephone == telephone).ExecuteUpdateAsync(c => c.SetProperty(x => x.Nom, nom), ct);
            utilisateur.NomAffiche = nom;
            await utilisateurs.UpdateAsync(utilisateur);
            return Results.Ok(new { jeton = emetteur.Emettre(utilisateur, await utilisateurs.GetRolesAsync(utilisateur)) });
        });

        groupe.MapGet("/accueil", async (ClaimsPrincipal moi, AounAutoDbContext db, ServiceOffres offres, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var telephone = Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var enCours = await db.Passages.AsNoTracking().Where(p => p.ClientId == client.Id && p.Etape != EtapePassage.Payee)
                .OrderBy(p => p.RecueLe)
                .Select(p => new VoitureEnCoursDto(p.Vehicule.Immatriculation, p.Etape, p.FinPrevueLe,
                    p.Etape == EtapePassage.Prete ? p.MontantTtc : null))
                .ToListAsync(ct);
            var visites = await db.Passages.AsNoTracking().Where(p => p.ClientId == client.Id && p.Etape == EtapePassage.Payee)
                .OrderByDescending(p => p.PayeeLe).Take(NombreVisites)
                .Select(p => new VisiteDto(p.PayeeLe!.Value, p.Poste, p.MontantTtc ?? 0m,
                    db.Bons.Where(b => b.Id == p.BonId).Select(b => b.Offre.Nom).FirstOrDefault()))
                .ToListAsync(ct);
            var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
            var devis = await (from d in db.Devis.AsNoTracking()
                               join p in db.Passages on d.PassageId equals p.Id
                               where p.ClientId == client.Id && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours)
                                     && d.Statut == StatutDevis.Envoye && d.ValableJusquau >= aujourdhui
                               orderby d.Numero
                               select new DevisEnAttenteDto(d.Jeton!, p.Vehicule.Immatriculation, d.Total, d.ValableJusquau!.Value)).ToListAsync(ct);
            return Results.Ok(new AccueilClientDto(client.Nom ?? "", await offres.CartesAsync(client.Id, ct),
                await offres.AvantagesAsync(client.Id, null, ct), enCours, visites, devis));
        });

        groupe.MapGet("/profil", async (ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
        {
            var telephone = Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            return client is null
                ? Results.NotFound()
                : Results.Ok(new ProfilDto(client.Nom ?? "", client.Telephone, client.DateNaissance, client.AccepteOffres));
        });

        groupe.MapPut("/profil", async (ModificationProfil m, ClaimsPrincipal moi, AounAutoDbContext db, ServiceOffres offres,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var telephone = Telephone(moi);
            var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            var dateSaisie = false;
            if (m.DateNaissance is { } naissance && naissance != client.DateNaissance)
            {
                if (naissance < NaissanceMinimum || naissance > HeureTunisie.Jour(maintenant))
                    return Results.BadRequest(new { erreur = "Date de naissance invalide." });
                // Saisie une seule fois par le client : ensuite seul le garage la corrige.
                if (client.DateNaissance is not null)
                    return Results.Conflict(new { erreur = "Votre date de naissance est déjà enregistrée ; demandez au garage pour la corriger." });
                client.DateNaissance = naissance;
                dateSaisie = true;
            }
            if (m.AccepteOffres != client.AccepteOffres)
                (client.AccepteOffres, client.AccepteOffresLe) = (m.AccepteOffres, maintenant);
            await db.SaveChangesAsync(ct);
            if (dateSaisie)
                await offres.CreerBonAnniversaireAsync(client.Id, ct);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Numéro E.164 du client connecté (il est aussi la clé de sa fiche).</summary>
    public static string Telephone(ClaimsPrincipal moi) => moi.FindFirstValue("phone_number") ?? "";
}
