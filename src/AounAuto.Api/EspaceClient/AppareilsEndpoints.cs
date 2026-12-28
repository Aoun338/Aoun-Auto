using System.Security.Claims;
using AounAuto.Domain.EspaceClient;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.Offres;
using AounAuto.Infrastructure.Wallet;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

public sealed record AppareilVu(string? Identifiant, string? Modele, bool Installee);
public sealed record ClesAbonnement(string? P256dh, string? Auth);
public sealed record DemandeAbonnement(string? Endpoint, ClesAbonnement? Keys, string? IdentifiantAppareil);
public sealed record DesabonnementPush(string? Endpoint);
public sealed record CarteMembreDto(string Numero, string Nom, DateTimeOffset MembreDepuis, bool GoogleWallet, bool NotificationsActives);

/// <summary>
/// Accueil par QR code : appareil du client, notifications du navigateur, carte de membre et Google Wallet.
/// Comme le reste de l'espace client, chaque route ne touche que la fiche du numéro porté par le jeton.
/// </summary>
public static class AppareilsEndpoints
{
    /// <summary>Au-delà, le plus ancien appareil abonné est retiré (un client n'a pas 10 téléphones).</summary>
    public const int AbonnementsMaximum = 10;

    public static IEndpointRouteBuilder MapAppareilsClient(this IEndpointRouteBuilder app)
    {
        // Clé publique VAPID : le navigateur en a besoin pour s'abonner ; elle n'a rien de secret.
        app.MapGet("/api/notifications/cle", async (ClesVapid cles, CancellationToken ct) =>
            Results.Ok(new { clePublique = (await cles.LireAsync(ct)).Publique })).WithTags("Espace client");

        var groupe = app.MapGroup("/api/client").RequireAuthorization("Client").WithTags("Espace client");

        groupe.MapPost("/appareil", async (AppareilVu vu, HttpRequest requete, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var identifiant = vu.Identifiant?.Trim();
            if (string.IsNullOrEmpty(identifiant) || identifiant.Length > AppareilClient.IdentifiantMax)
                return Results.BadRequest(new { erreur = "Appareil inconnu." });
            var clientId = await ClientIdAsync(moi, db, ct);
            if (clientId is null)
                return Results.NotFound();

            var userAgent = requete.Headers.UserAgent.ToString();
            if (userAgent.Length > AppareilClient.UserAgentMax)
                userAgent = userAgent[..AppareilClient.UserAgentMax];
            var (plateforme, navigateur) = DescriptionAppareil.Lire(userAgent);
            var maintenant = horloge.GetUtcNow();
            var appareil = await db.AppareilsClients.SingleOrDefaultAsync(a => a.ClientId == clientId && a.Identifiant == identifiant, ct);
            if (appareil is null)
            {
                appareil = new AppareilClient { ClientId = clientId.Value, Identifiant = identifiant, PremiereVisiteLe = maintenant };
                db.AppareilsClients.Add(appareil);
            }
            appareil.Plateforme = plateforme;
            appareil.Navigateur = navigateur;
            appareil.Modele = DescriptionAppareil.Modele(vu.Modele) ?? appareil.Modele;
            appareil.Installee = vu.Installee;
            appareil.UserAgent = userAgent;
            appareil.DerniereVisiteLe = maintenant;
            appareil.Visites++;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Deux onglets au même moment : la première visite suffit.
            }
            return Results.NoContent();
        });

        groupe.MapPost("/notifications", async (DemandeAbonnement d, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            if (!ServiceNotifications.EndpointAcceptable(d.Endpoint) || d.Keys is not { P256dh.Length: > 0 and <= 200, Auth.Length: > 0 and <= 100 })
                return Results.BadRequest(new { erreur = "Abonnement aux notifications invalide." });
            var clientId = await ClientIdAsync(moi, db, ct);
            if (clientId is null)
                return Results.NotFound();
            var identifiant = d.IdentifiantAppareil is { Length: > 0 and <= AppareilClient.IdentifiantMax } i ? i : null;

            // Un même navigateur peut changer de propriétaire (téléphone prêté, revendu) : l'abonnement suit le dernier client connecté.
            var abonnement = await db.AbonnementsPush.SingleOrDefaultAsync(a => a.Endpoint == d.Endpoint, ct);
            if (abonnement is null)
            {
                abonnement = new AbonnementPush { Endpoint = d.Endpoint!, CreeLe = horloge.GetUtcNow() };
                db.AbonnementsPush.Add(abonnement);
            }
            (abonnement.ClientId, abonnement.P256dh, abonnement.Auth, abonnement.IdentifiantAppareil) =
                (clientId.Value, d.Keys.P256dh!, d.Keys.Auth!, identifiant);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Réessayez dans un instant." });
            }
            var enTrop = await db.AbonnementsPush.Where(a => a.ClientId == clientId).OrderByDescending(a => a.CreeLe)
                .Skip(AbonnementsMaximum).Select(a => a.Id).ToListAsync(ct);
            if (enTrop.Count > 0)
                await db.AbonnementsPush.Where(a => enTrop.Contains(a.Id)).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        groupe.MapPost("/notifications/retrait", async (DesabonnementPush d, ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
        {
            var clientId = await ClientIdAsync(moi, db, ct);
            await db.AbonnementsPush.Where(a => a.ClientId == clientId && a.Endpoint == d.Endpoint).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        groupe.MapGet("/carte", async (ClaimsPrincipal moi, AounAutoDbContext db, GoogleWallet google, CancellationToken ct) =>
        {
            var telephone = EspaceClientEndpoints.Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var nomGarage = await db.Reglages.Select(r => r.Nom).SingleAsync(ct);
            return Results.Ok(new CarteMembreDto(GoogleWallet.NumeroAffiche(client.NumeroMembre, nomGarage), client.Nom ?? "", client.CreeLe,
                google.Configure, await db.AbonnementsPush.AnyAsync(a => a.ClientId == client.Id, ct)));
        });

        groupe.MapPost("/wallet/google", async (ClaimsPrincipal moi, AounAutoDbContext db, GoogleWallet google, ServiceOffres offres,
            TimeProvider horloge, CancellationToken ct) =>
        {
            if (!google.Configure)
                return Results.NotFound(new { erreur = "Google Wallet n'est pas encore disponible." });
            var telephone = EspaceClientEndpoints.Telephone(moi);
            var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
                return Results.NotFound();
            var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
            var lien = google.LienEnregistrement(client, nomGarage, (await offres.CartesAsync(client.Id, ct)).FirstOrDefault());
            // Noté dès que le lien est donné : les tampons suivants mettront la carte à jour si le client l'a bien ajoutée.
            if (!await db.CartesWallet.AnyAsync(c => c.ClientId == client.Id && c.Fournisseur == CarteWallet.Google, ct))
            {
                db.CartesWallet.Add(new CarteWallet
                {
                    ClientId = client.Id, Fournisseur = CarteWallet.Google, ObjetId = google.IdObjet(client.Id), CreeLe = horloge.GetUtcNow(),
                });
                try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { /* déjà notée par un autre clic */ }
            }
            return Results.Ok(new { lien });
        });

        return app;
    }

    private static async Task<Guid?> ClientIdAsync(ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct)
    {
        var telephone = EspaceClientEndpoints.Telephone(moi);
        return await db.Clients.Where(c => c.Telephone == telephone).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
    }
}
