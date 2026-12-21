using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AounAuto.Api;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AounAuto.Tests.Api.ApiFactory;
using static AounAuto.Tests.Api.AvantagesAtelierApiTests;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class AppareilsApiTests(BaseDeTestFixture baseDeTest)
{
    private const string Android = "Mozilla/5.0 (Linux; Android 14; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";

    private readonly EnvoiFactice _whatsapp = new();
    private readonly ServicePushFactice _push = new();

    private ApiFactory Factory(Action<IServiceCollection>? plus = null) => new(baseDeTest)
    {
        Remplacements = s =>
        {
            s.AddSingleton<IEnvoiWhatsApp>(_whatsapp);
            s.AddHttpClient<ServiceNotifications>().ConfigurePrimaryHttpMessageHandler(() => _push);
            plus?.Invoke(s);
        },
    };

    private static object Abonnement(string endpoint)
    {
        using var navigateur = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = navigateur.ExportParameters(false).Q;
        return new
        {
            endpoint,
            keys = new { p256dh = ChiffrementWebPush.Base64Url([4, .. q.X!, .. q.Y!]), auth = ChiffrementWebPush.Base64Url(RandomNumberGenerator.GetBytes(16)) },
            identifiantAppareil = "appareil-1",
        };
    }

    [Fact]
    public async Task Appareil_note_et_reconnu_a_la_visite_suivante()
    {
        using var factory = Factory();
        var tel = NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(tel);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Android);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/client/appareil", new { identifiant = "abc-123", modele = "SM-A546B", installee = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/client/appareil", new { identifiant = "abc-123", installee = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/client/appareil", new { identifiant = "" })).StatusCode);

        await using var db = baseDeTest.CreerContexte();
        var appareil = await db.AppareilsClients.SingleAsync(a => a.Identifiant == "abc-123" && db.Clients.Any(c => c.Id == a.ClientId && c.Telephone == tel));
        Assert.Equal(("Android", "Chrome", "SM-A546B", true, 2), (appareil.Plateforme, appareil.Navigateur, appareil.Modele, appareil.Installee, appareil.Visites));
    }

    [Fact]
    public async Task Abonnement_notifications_controle_et_suit_le_dernier_client()
    {
        using var factory = Factory();
        var a = await factory.ClientConnecteAsync(NumeroAuHasard());
        var b = await factory.ClientConnecteAsync(NumeroAuHasard());
        var endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/client/notifications", Abonnement("https://interne.local/x"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await a.PostAsJsonAsync("/api/client/notifications", Abonnement(endpoint))).StatusCode);
        Assert.True((await a.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("notificationsActives").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsJsonAsync("/api/client/notifications", Abonnement(endpoint))).StatusCode);

        Assert.False((await a.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("notificationsActives").GetBoolean());
        Assert.True((await b.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("notificationsActives").GetBoolean());
        await b.PostAsJsonAsync("/api/client/notifications/retrait", new { endpoint });
        Assert.False((await b.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("notificationsActives").GetBoolean());
    }

    [Fact]
    public async Task Cle_publique_stable_et_anonyme()
    {
        using var factory = Factory();
        var anonyme = factory.CreateClient();

        var premiere = (await anonyme.GetFromJsonAsync<JsonElement>("/api/notifications/cle")).GetProperty("clePublique").GetString();
        var seconde = (await anonyme.GetFromJsonAsync<JsonElement>("/api/notifications/cle")).GetProperty("clePublique").GetString();

        Assert.Equal(premiere, seconde);
        Assert.Equal(65, ChiffrementWebPush.DepuisBase64Url(premiere!).Length);
    }

    [Fact]
    public async Task Carte_de_membre_numerotee_et_wallet_ferme_sans_reglage()
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        var carte = await client.GetFromJsonAsync<JsonElement>("/api/client/carte");

        Assert.Matches(@"^AA \d{3} \d{3}$", carte.GetProperty("numero").GetString());
        Assert.False(carte.GetProperty("googleWallet").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/client/wallet/google", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/client/carte")).StatusCode);
    }

    [Fact]
    public async Task Lien_google_wallet_signe_avec_la_carte_du_client()
    {
        using var rsa = RSA.Create(2048);
        var compte = JsonSerializer.Serialize(new { client_email = "wallet@projet.iam.gserviceaccount.com", private_key = rsa.ExportPkcs8PrivateKeyPem() });
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte());
        using var factory = Factory(s => s.Configure<AounAuto.Infrastructure.Wallet.OptionsGoogleWallet>(o =>
        {
            o.IdEmetteur = "3388000000012345";
            o.CompteServiceJson = compte;
            o.Origine = "https://aoun-auto.example";
        }));
        var tel = NumeroAuHasard();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        await VoitureAsync(admin, tel, AounAuto.Domain.Garage.TypePoste.Lavage, 20m);
        var client = await factory.ClientConnecteAsync(tel);

        Assert.True((await client.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("googleWallet").GetBoolean());
        var lien = (await (await client.PostAsync("/api/client/wallet/google", null)).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("lien").GetString()!;

        Assert.StartsWith("https://pay.google.com/gp/v/save/", lien);
        var jwt = lien["https://pay.google.com/gp/v/save/".Length..].Split('.');
        Assert.True(rsa.VerifyData(System.Text.Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), ChiffrementWebPush.DepuisBase64Url(jwt[2]),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        var charge = JsonDocument.Parse(ChiffrementWebPush.DepuisBase64Url(jwt[1])).RootElement;
        Assert.Equal("savetowallet", charge.GetProperty("typ").GetString());
        var objet = charge.GetProperty("payload").GetProperty("loyaltyObjects")[0];
        Assert.Equal("1 / 5", objet.GetProperty("loyaltyPoints").GetProperty("balance").GetProperty("string").GetString());
        Assert.Equal("3388000000012345.carte-fidelite", objet.GetProperty("classId").GetString());
        await using var db = baseDeTest.CreerContexte();
        Assert.True(await db.CartesWallet.AnyAsync(c => db.Clients.Any(x => x.Id == c.ClientId && x.Telephone == tel)));
    }

    [Fact]
    public async Task Promo_par_notification_si_activee_sinon_whatsapp()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        await using (var db = baseDeTest.CreerContexte())
            await db.Clients.ExecuteUpdateAsync(c => c.SetProperty(x => x.AccepteOffres, false));
        var telPush = NumeroAuHasard();
        var telWhatsApp = NumeroAuHasard();
        var avecPush = await factory.ClientConnecteAsync(telPush);
        var sansPush = await factory.ClientConnecteAsync(telWhatsApp);
        foreach (var c in new[] { avecPush, sansPush })
            await c.PutAsJsonAsync("/api/client/profil", new { accepteOffres = true });
        var endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";
        await avecPush.PostAsJsonAsync("/api/client/notifications", Abonnement(endpoint));

        var apercu = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/offres/{offres.Offres[0].Id}/envoi");
        Assert.Equal((2, 1, 1, 0.0225m), (apercu.GetProperty("destinataires").GetInt32(), apercu.GetProperty("parNotification").GetInt32(),
            apercu.GetProperty("parWhatsApp").GetInt32(), apercu.GetProperty("coutEstimeUsd").GetDecimal()));

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EnvoiPromo>().ExecuterAsync(offres.Offres[0].Id, CancellationToken.None);

        var requete = Assert.Single(_push.Requetes);
        Assert.Equal(endpoint, requete.Endpoint);
        Assert.Equal("aes128gcm", requete.Encodage);
        Assert.StartsWith("vapid t=", requete.Autorisation);
        Assert.DoesNotContain(_whatsapp.Modeles, m => m.Telephone == telPush);
        Assert.Contains(_whatsapp.Modeles, m => m.Telephone == telWhatsApp);
    }

    [Fact]
    public async Task Abonnement_expire_efface_puis_whatsapp()
    {
        _push.Statut = HttpStatusCode.Gone;
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        await using (var db = baseDeTest.CreerContexte())
            await db.Clients.ExecuteUpdateAsync(c => c.SetProperty(x => x.AccepteOffres, false));
        var tel = NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(tel);
        await client.PutAsJsonAsync("/api/client/profil", new { accepteOffres = true });
        await client.PostAsJsonAsync("/api/client/notifications", Abonnement($"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}"));

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EnvoiPromo>().ExecuterAsync(offres.Offres[0].Id, CancellationToken.None);

        Assert.Contains(_whatsapp.Modeles, m => m.Telephone == tel);
        Assert.False((await client.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("notificationsActives").GetBoolean());
    }

    /// <summary>Service de notifications factice : garde les requêtes, répond le statut choisi.</summary>
    private sealed class ServicePushFactice : HttpMessageHandler
    {
        public sealed record Requete(string Endpoint, string? Encodage, string? Autorisation);
        public List<Requete> Requetes { get; } = [];
        public HttpStatusCode Statut { get; set; } = HttpStatusCode.Created;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requetes)
                Requetes.Add(new Requete(request.RequestUri!.ToString(), request.Content?.Headers.ContentEncoding.FirstOrDefault(),
                    request.Headers.TryGetValues("Authorization", out var a) ? a.First() : null));
            return Task.FromResult(new HttpResponseMessage(Statut));
        }
    }
}
