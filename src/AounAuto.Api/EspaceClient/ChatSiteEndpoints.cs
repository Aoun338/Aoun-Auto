using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

public sealed record EnvoiChat(string? Texte, RaccourciChat? Raccourci);
public sealed record CoordonneesChat(string? Nom, string? Telephone, string? Voiture, string? Besoin);
public sealed record MessageChatDto(Guid Id, AuteurMessage Auteur, string Texte, ActionChat? Action, bool Photo, DateTimeOffset Le);

/// <param name="Jeton">Donné une seule fois, à l'ouverture de la discussion ; le navigateur le garde.</param>
/// <param name="Suivre">Le garage doit ou va répondre : la fenêtre vérifie s'il y a du nouveau.</param>
public sealed record DiscussionChatDto(string? Jeton, bool Suivre, bool Joignable, List<MessageChatDto> Messages);

/// <summary>Freins du chat public, par adresse et au total (une adresse peut être partagée par beaucoup de téléphones).</summary>
public sealed class LimiteurChat : IDisposable
{
    private readonly PartitionedRateLimiter<string> _ouvertures = ParAdresse(30, TimeSpan.FromHours(1));
    private readonly PartitionedRateLimiter<string> _envois = ParAdresse(120, TimeSpan.FromMinutes(10));
    private readonly FixedWindowRateLimiter _photos = Total(200, TimeSpan.FromDays(1));
    private readonly FixedWindowRateLimiter _alertes = Total(20, TimeSpan.FromHours(1));

    public bool Ouvrir(HttpContext http) => Prendre(_ouvertures, http);
    public bool Envoyer(HttpContext http) => Prendre(_envois, http);
    public bool Photo() => Prendre(_photos);
    public bool Alerter() => Prendre(_alertes);

    private static PartitionedRateLimiter<string> ParAdresse(int nombre, TimeSpan duree) =>
        PartitionedRateLimiter.Create<string, string>(adresse => RateLimitPartition.GetFixedWindowLimiter(adresse,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = nombre, Window = duree, QueueLimit = 0 }));

    private static FixedWindowRateLimiter Total(int nombre, TimeSpan duree) =>
        new(new FixedWindowRateLimiterOptions { PermitLimit = nombre, Window = duree, QueueLimit = 0 });

    private static bool Prendre(PartitionedRateLimiter<string> limiteur, HttpContext http)
    {
        using var bail = limiteur.AttemptAcquire(http.Connection.RemoteIpAddress?.ToString() ?? "inconnue");
        return bail.IsAcquired;
    }

    private static bool Prendre(FixedWindowRateLimiter limiteur)
    {
        using var bail = limiteur.AttemptAcquire();
        return bail.IsAcquired;
    }

    public void Dispose()
    {
        _ouvertures.Dispose();
        _envois.Dispose();
        _photos.Dispose();
        _alertes.Dispose();
    }
}

/// <summary>Prévient le gérant sur WhatsApp qu'un visiteur joignable attend une réponse sur le site.</summary>
public sealed class AlerteChatSite(IEnvoiWhatsApp envoi, IConfiguration configuration, LimiteurChat limiteur, ILogger<AlerteChatSite> journal)
{
    /// <summary>Modèle Meta à faire valider (Utilitaire), texte dans docs/developpement.md.</summary>
    public const string Modele = "message_site";

    public async Task PrevenirAsync(DiscussionSite d, string demande, CancellationToken ct)
    {
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var gerant) || !limiteur.Alerter())
        {
            journal.LogWarning("Alerte du chat {Id} non envoyée (numéro du gérant absent ou trop d'alertes) : visible dans l'appli", d.Id);
            return;
        }
        try
        {
            await envoi.EnvoyerModeleAsync(gerant, Modele, "fr",
                [UneLigne(d.Nom ?? "Un visiteur", 60), d.Telephone ?? "sans numéro", UneLigne(demande, 200)], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte du chat {Id} non envoyée ; la discussion reste visible dans l'appli", d.Id);
        }
    }

    /// <summary>Meta refuse les retours à la ligne et les espaces répétés dans un paramètre de modèle.</summary>
    private static string UneLigne(string texte, int maximum)
    {
        var ligne = string.Join(' ', texte.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return ligne.Length > maximum ? ligne[..(maximum - 1)] + "…" : ligne;
    }
}

/// <summary>
/// Fenêtre de chat du site client, ouverte à tous. Une discussion n'est lisible qu'avec son jeton (en-tête X-Discussion).
/// Si le visiteur est aussi connecté à son espace client, l'assistant peut lui parler de sa voiture et de ses rendez-vous.
/// </summary>
public static class ChatSiteEndpoints
{
    public const string EnTeteJeton = "X-Discussion";
    public const long TaillePhotoMaximum = 2 * 1024 * 1024;

    private static readonly IResult TropDeMessages = Results.Json(
        new { erreur = "Trop de messages en peu de temps : réessayez dans quelques minutes." }, statusCode: StatusCodes.Status429TooManyRequests);

    public static IEndpointRouteBuilder MapChatSite(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/site/chat").WithTags("Chat du site");

        groupe.MapGet("", async (HttpContext http, AounAutoDbContext db, CancellationToken ct) =>
            await TrouverAsync(http, db, ct) is { } d ? Results.Ok(await VersDtoAsync(db, d, null, ct)) : Results.NotFound());

        groupe.MapPost("/messages", async (EnvoiChat envoi, HttpContext http, AounAutoDbContext db, AssistantSite assistant, LimiteurChat limiteur,
            AlerteChatSite alerte, IAuthorizationService autorisation, TimeProvider horloge, CancellationToken ct) =>
        {
            var texte = envoi.Raccourci is { } r ? Enum.IsDefined(r) ? AssistantSite.Libelle(r) : null : envoi.Texte?.Trim();
            if (string.IsNullOrEmpty(texte))
                return Results.BadRequest(new { erreur = "Écrivez votre message." });
            if (texte.Length > MessageSite.TexteMaximum)
                return Results.BadRequest(new { erreur = $"Message trop long ({MessageSite.TexteMaximum} caractères au maximum)." });

            var (discussion, jeton, refus) = await ObtenirAsync(http, db, limiteur, horloge, ct);
            if (refus is not null)
                return refus;
            var client = await ClientAsync(http.User, autorisation, db, ct);
            Reconnaitre(discussion!, client);
            var attendait = discussion!.AttendReponse;
            Ajouter(db, discussion, horloge, m => m.Texte = texte);
            await db.SaveChangesAsync(ct); // le message du visiteur est gardé même si l'assistant échoue

            await assistant.RepondreAsync(discussion, envoi.Raccourci, client?.Id, ct);
            if (discussion.AttendReponse && !attendait && discussion.Telephone is not null)
                await alerte.PrevenirAsync(discussion, texte, ct);
            return Results.Ok(await VersDtoAsync(db, discussion, jeton, ct));
        });

        groupe.MapPost("/coordonnees", async (CoordonneesChat c, HttpContext http, AounAutoDbContext db, AssistantSite assistant, LimiteurChat limiteur,
            AlerteChatSite alerte, IAuthorizationService autorisation, TimeProvider horloge, CancellationToken ct) =>
        {
            var client = await ClientAsync(http.User, autorisation, db, ct);
            var nom = c.Nom?.Trim();
            var voiture = c.Voiture?.Trim();
            var besoin = c.Besoin?.Trim();
            string? telephone = null;
            if (client is null)
            {
                if (string.IsNullOrEmpty(nom) || nom.Length > DiscussionSite.NomMaximum)
                    return Results.BadRequest(new { erreur = "Indiquez votre prénom." });
                if (!NumeroTelephone.TryNormaliser(c.Telephone, out telephone))
                    return Results.BadRequest(new { erreur = "Numéro invalide : 8 chiffres tunisiens (ex. 22 123 456)." });
            }
            if (voiture?.Length > DiscussionSite.VoitureMaximum)
                return Results.BadRequest(new { erreur = $"Voiture : {DiscussionSite.VoitureMaximum} caractères au maximum." });
            if (besoin?.Length > MessageSite.TexteMaximum)
                return Results.BadRequest(new { erreur = $"Message trop long ({MessageSite.TexteMaximum} caractères au maximum)." });

            var (discussion, jeton, refus) = await ObtenirAsync(http, db, limiteur, horloge, ct);
            if (refus is not null)
                return refus;
            Reconnaitre(discussion!, client);
            if (client is null)
                (discussion!.Nom, discussion.Telephone, discussion.TelephoneVerifie) = (nom, telephone, false);
            if (!string.IsNullOrEmpty(voiture))
                discussion!.Voiture = voiture;

            var recapitulatif = string.Join('\n', new[] { besoin, string.IsNullOrEmpty(voiture) ? null : $"Voiture : {voiture}" }
                .Where(l => !string.IsNullOrEmpty(l)));
            if (recapitulatif.Length == 0)
                recapitulatif = "Rappelez-moi, s'il vous plaît.";
            Ajouter(db, discussion!, horloge, m => m.Texte = recapitulatif);
            await db.SaveChangesAsync(ct); // avant la réponse, pour garder l'ordre des deux messages
            discussion!.PasserAuGarage(string.IsNullOrEmpty(besoin) ? discussion.RaisonATraiter ?? "Demande à être rappelé" : $"Demande : {besoin}");
            assistant.Ajouter(discussion, $"Merci {discussion.Nom ?? "à vous"}. Le garage a votre demande : il vous répond ici ou au {NumeroLisible(discussion.Telephone!)}.");
            await db.SaveChangesAsync(ct);
            await alerte.PrevenirAsync(discussion, recapitulatif, ct);
            return Results.Ok(await VersDtoAsync(db, discussion, jeton, ct));
        });

        groupe.MapPost("/photos", async (IFormFile? photo, HttpContext http, AounAutoDbContext db, AssistantSite assistant, LimiteurChat limiteur,
            AlerteChatSite alerte, IAuthorizationService autorisation, IStockagePhotos stockage, TimeProvider horloge, CancellationToken ct) =>
        {
            if (photo is null || photo.Length == 0)
                return Results.BadRequest(new { erreur = "Aucune photo reçue." });
            if (photo.Length > TaillePhotoMaximum)
                return Results.BadRequest(new { erreur = "Photo trop lourde (2 Mo au maximum)." });
            using var memoire = new MemoryStream((int)photo.Length);
            await photo.CopyToAsync(memoire, ct);
            if (FormatImage.Detecter(memoire.GetBuffer().AsSpan(0, (int)memoire.Length)) is not var (type, extension))
                return Results.BadRequest(new { erreur = "Ce fichier n'est pas une photo (JPEG, PNG ou WebP)." });

            var (discussion, jeton, refus) = await ObtenirAsync(http, db, limiteur, horloge, ct);
            if (refus is not null)
                return refus;
            if (await db.MessagesSite.CountAsync(m => m.DiscussionId == discussion!.Id && m.PhotoFichier != null, ct) >= DiscussionSite.PhotosMaximum)
                return Results.BadRequest(new { erreur = $"{DiscussionSite.PhotosMaximum} photos au maximum : laissez votre numéro, le garage vous appelle." });
            if (!limiteur.Photo())
                return TropDeMessages;
            Reconnaitre(discussion!, await ClientAsync(http.User, autorisation, db, ct));

            var fichier = $"site-{horloge.GetUtcNow():yyyy-MM}/{Guid.NewGuid():N}.{extension}";
            memoire.Position = 0;
            await stockage.EnregistrerAsync(fichier, memoire, ct);
            try
            {
                Ajouter(db, discussion!, horloge, m => (m.PhotoFichier, m.PhotoType) = (fichier, type));
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                stockage.Supprimer(fichier); // pas de fichier orphelin si la base refuse
                throw;
            }

            var attendait = discussion!.AttendReponse;
            var joignable = discussion.Telephone is not null;
            if (joignable)
                discussion.PasserAuGarage(discussion.RaisonATraiter ?? "Le visiteur a envoyé une photo");
            // Plusieurs photos à la suite : une seule réponse de l'assistant.
            var reponse = joignable ? AssistantSite.PhotoTransmise : AssistantSite.PhotoSansNumero;
            var derniere = await db.MessagesSite.AsNoTracking().Where(m => m.DiscussionId == discussion.Id && m.Auteur != AuteurMessage.Client)
                .OrderByDescending(m => m.Numero).Select(m => m.Texte).FirstOrDefaultAsync(ct);
            if (discussion.Statut != StatutConversation.Gerant && (derniere != reponse || !joignable))
            {
                if (derniere == reponse)
                    // La demande de coordonnées doit rester sous la dernière photo.
                    await db.MessagesSite.Where(m => m.DiscussionId == discussion.Id && m.Texte == reponse).ExecuteDeleteAsync(ct);
                assistant.Ajouter(discussion, reponse, joignable ? null : ActionChat.Coordonnees);
            }
            await db.SaveChangesAsync(ct);
            if (joignable && !attendait)
                await alerte.PrevenirAsync(discussion, "Photo envoyée depuis le site", ct);
            return Results.Ok(await VersDtoAsync(db, discussion, jeton, ct));
        }).DisableAntiforgery(); // jeton dans un en-tête, pas de cookie : pas de risque CSRF

        groupe.MapGet("/photos/{id:guid}", async (Guid id, HttpContext http, AounAutoDbContext db, IStockagePhotos stockage, CancellationToken ct) =>
        {
            if (await TrouverAsync(http, db, ct) is not { } d)
                return Results.NotFound();
            var m = await db.MessagesSite.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.DiscussionId == d.Id && x.PhotoFichier != null, ct);
            return m is null || stockage.Ouvrir(m.PhotoFichier!) is not { } flux ? Results.NotFound() : Results.File(flux, m.PhotoType!);
        });

        return app;
    }

    private static string Hacher(string jeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));

    private static async Task<DiscussionSite?> TrouverAsync(HttpContext http, AounAutoDbContext db, CancellationToken ct)
    {
        var jeton = http.Request.Headers[EnTeteJeton].ToString();
        if (jeton.Length is 0 or > 100)
            return null;
        var hache = Hacher(jeton);
        return await db.DiscussionsSite.SingleOrDefaultAsync(d => d.JetonHache == hache, ct);
    }

    /// <summary>La discussion du jeton, ou une nouvelle (le jeton n'est alors rendu qu'une fois). Refus si le visiteur va trop vite.</summary>
    private static async Task<(DiscussionSite? Discussion, string? Jeton, IResult? Refus)> ObtenirAsync(HttpContext http, AounAutoDbContext db,
        LimiteurChat limiteur, TimeProvider horloge, CancellationToken ct)
    {
        if (!limiteur.Envoyer(http))
            return (null, null, TropDeMessages);
        if (await TrouverAsync(http, db, ct) is { } existante)
            return await db.MessagesSite.CountAsync(m => m.DiscussionId == existante.Id && m.Auteur == AuteurMessage.Client, ct) >= DiscussionSite.MessagesClientMaximum
                ? (null, null, Results.BadRequest(new { erreur = "Cette discussion est trop longue : appelez le garage ou écrivez-lui sur WhatsApp." }))
                : (existante, null, null);
        if (!limiteur.Ouvrir(http))
            return (null, null, TropDeMessages);
        var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var maintenant = horloge.GetUtcNow();
        var nouvelle = new DiscussionSite { JetonHache = Hacher(jeton), CreeLe = maintenant, DernierMessageLe = maintenant };
        db.DiscussionsSite.Add(nouvelle);
        return (nouvelle, jeton, null);
    }

    private static void Ajouter(AounAutoDbContext db, DiscussionSite d, TimeProvider horloge, Action<MessageSite> remplir)
    {
        var message = new MessageSite { DiscussionId = d.Id, Auteur = AuteurMessage.Client, Le = horloge.GetUtcNow() };
        remplir(message);
        db.MessagesSite.Add(message);
        d.DernierMessageLe = message.Le;
    }

    /// <summary>Le client connecté à son espace (compte actif), sinon null : le chat est ouvert à tous.</summary>
    private static async Task<Client?> ClientAsync(ClaimsPrincipal moi, IAuthorizationService autorisation, AounAutoDbContext db, CancellationToken ct)
    {
        if (moi.Identity?.IsAuthenticated != true || !(await autorisation.AuthorizeAsync(moi, "Client")).Succeeded)
            return null;
        var telephone = EspaceClientEndpoints.Telephone(moi);
        return await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
    }

    private static void Reconnaitre(DiscussionSite d, Client? client)
    {
        if (client is not null)
            (d.Nom, d.Telephone, d.TelephoneVerifie) = (client.Nom, client.Telephone, true);
    }

    private static string NumeroLisible(string e164) =>
        e164.Length == 12 && e164.StartsWith("+216", StringComparison.Ordinal) ? $"{e164[4..6]} {e164[6..9]} {e164[9..]}" : e164;

    private static async Task<DiscussionChatDto> VersDtoAsync(AounAutoDbContext db, DiscussionSite d, string? jeton, CancellationToken ct)
    {
        var messages = await db.MessagesSite.AsNoTracking().Where(m => m.DiscussionId == d.Id).OrderByDescending(m => m.Numero).Take(100)
            .Select(m => new MessageChatDto(m.Id, m.Auteur, m.Texte, m.Action, m.PhotoFichier != null, m.Le)).ToListAsync(ct);
        messages.Reverse();
        return new DiscussionChatDto(jeton, d.Statut != StatutConversation.Agent, d.Telephone is not null, messages);
    }
}
