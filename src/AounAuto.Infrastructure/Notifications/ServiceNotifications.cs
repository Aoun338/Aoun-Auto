using System.Net;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.EspaceClient;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Notifications;

/// <summary>Contenu d'une notification : le service worker de l'appli client l'affiche et ouvre Url au toucher.</summary>
public sealed record Notification(string Titre, string Texte, string Url = "/");

public enum ResultatPush
{
    Envoyee,
    /// <summary>Le navigateur a retiré l'abonnement (404 ou 410) : on l'efface.</summary>
    Expiree,
    Echec,
}

/// <summary>Clés VAPID : celles de la configuration (WebPush:ClePublique / ClePrivee) sinon créées une fois et gardées en base.</summary>
public sealed class ClesVapid(AounAutoDbContext db, IConfiguration configuration)
{
    public async Task<(string Publique, string Privee)> LireAsync(CancellationToken ct)
    {
        if (configuration["WebPush:ClePublique"] is { Length: > 0 } pub && configuration["WebPush:ClePrivee"] is { Length: > 0 } priv)
            return (pub, priv);
        var cles = await db.ClesServeur.AsNoTracking()
            .Where(c => c.Nom == CleServeur.VapidPublique || c.Nom == CleServeur.VapidPrivee)
            .ToDictionaryAsync(c => c.Nom, c => c.Valeur, ct);
        if (cles.TryGetValue(CleServeur.VapidPublique, out var publique) && cles.TryGetValue(CleServeur.VapidPrivee, out var privee))
            return (publique, privee);

        var nouvelles = ChiffrementWebPush.NouvellesCles();
        db.ClesServeur.AddRange(
            new CleServeur { Nom = CleServeur.VapidPublique, Valeur = nouvelles.Publique },
            new CleServeur { Nom = CleServeur.VapidPrivee, Valeur = nouvelles.Privee });
        try
        {
            await db.SaveChangesAsync(ct);
            return nouvelles;
        }
        catch (DbUpdateException)
        {
            // Créées au même moment par une autre requête : on garde les siennes.
            db.ChangeTracker.Clear();
            return await LireAsync(ct);
        }
    }
}

/// <summary>Envoie les notifications du navigateur (Web Push) : gratuit, sans intermédiaire.</summary>
public sealed class ServiceNotifications(AounAutoDbContext db, ClesVapid cles, HttpClient http, IConfiguration configuration,
    TimeProvider horloge, ILogger<ServiceNotifications> journal)
{
    /// <summary>Envoie à tous les appareils abonnés du client ; renvoie le nombre d'appareils atteints.</summary>
    public async Task<int> EnvoyerAuClientAsync(Guid clientId, Notification notification, CancellationToken ct)
    {
        var abonnements = await db.AbonnementsPush.Where(a => a.ClientId == clientId).ToListAsync(ct);
        var atteints = 0;
        foreach (var abonnement in abonnements)
        {
            var resultat = await EnvoyerAsync(abonnement, notification, ct);
            if (resultat == ResultatPush.Envoyee)
            {
                atteints++;
                abonnement.DernierEnvoiLe = horloge.GetUtcNow();
            }
            else if (resultat == ResultatPush.Expiree)
                db.AbonnementsPush.Remove(abonnement);
        }
        await db.SaveChangesAsync(ct);
        return atteints;
    }

    public async Task<ResultatPush> EnvoyerAsync(AbonnementPush abonnement, Notification notification, CancellationToken ct)
    {
        try
        {
            var (publique, privee) = await cles.LireAsync(ct);
            // Contact exigé par Apple et Google : WebPush:Sujet, sinon l'adresse publique du site.
            var sujet = configuration["WebPush:Sujet"] is { Length: > 0 } s ? s
                : configuration["GoogleWallet:Origine"] is { Length: > 0 } o ? o : "https://localhost";
            var message = JsonSerializer.SerializeToUtf8Bytes(new { titre = notification.Titre, texte = notification.Texte, url = notification.Url });
            using var requete = new HttpRequestMessage(HttpMethod.Post, abonnement.Endpoint)
            {
                Content = new ByteArrayContent(ChiffrementWebPush.Chiffrer(message, abonnement.P256dh, abonnement.Auth)),
            };
            requete.Content.Headers.ContentType = new("application/octet-stream");
            requete.Content.Headers.ContentEncoding.Add("aes128gcm");
            requete.Headers.TryAddWithoutValidation("TTL", "86400");
            requete.Headers.TryAddWithoutValidation("Urgency", "normal");
            requete.Headers.TryAddWithoutValidation("Authorization",
                ChiffrementWebPush.EnteteVapid(abonnement.Endpoint, publique, privee, sujet, horloge.GetUtcNow()));
            using var reponse = await http.SendAsync(requete, ct);
            if (reponse.IsSuccessStatusCode)
                return ResultatPush.Envoyee;
            if (reponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                return ResultatPush.Expiree;
            journal.LogWarning("Notification refusée ({Statut}) : {Corps}", (int)reponse.StatusCode,
                await reponse.Content.ReadAsStringAsync(ct));
            return ResultatPush.Echec;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or ArgumentException or FormatException)
        {
            journal.LogWarning("Notification non envoyée : {Erreur}", e.Message);
            return ResultatPush.Echec;
        }
    }

    /// <summary>Services de notifications des navigateurs (Chrome, Samsung, Edge, Firefox, Safari).</summary>
    private static readonly string[] ServicesConnus =
        ["fcm.googleapis.com", "android.googleapis.com", "push.services.mozilla.com", "push.apple.com", "notify.windows.com"];

    /// <summary>
    /// Adresse acceptée pour un abonnement : HTTPS chez un service de notifications connu. Le serveur n'appelle
    /// donc jamais une adresse choisie librement par un client.
    /// </summary>
    public static bool EndpointAcceptable(string? endpoint) =>
        endpoint is { Length: <= AbonnementPush.EndpointMax }
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && ServicesConnus.Any(h => uri.Host == h || uri.Host.EndsWith("." + h, StringComparison.Ordinal));
}
