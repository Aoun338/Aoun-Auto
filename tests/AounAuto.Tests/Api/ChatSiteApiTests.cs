using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

/// <summary>Chat du site client : visiteur sans compte, client connecté, réponses du garage.</summary>
[Collection("Base")]
public class ChatSiteApiTests(BaseDeTestFixture baseDeTest)
{
    private const string Chat = "/api/site/chat";
    private const string Garage = "/api/gerant/discussions-site";
    private readonly EnvoiFactice _envoi = new();

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private ApiFactory Fabrique(IModeleAgent? modele = null, int? quota = null) => new(baseDeTest)
    {
        Remplacements = services =>
        {
            services.AddSingleton<IEnvoiWhatsApp>(_envoi);
            if (modele is not null)
                services.AddSingleton(modele);
            if (quota is { } q)
                services.Configure<OptionsAgent>(o => o.ReponsesSiteParJour = q);
        },
    };

    private static async Task<JsonElement> Lire(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, $"{reponse.StatusCode} : {await reponse.Content.ReadAsStringAsync()}");
        return await reponse.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Premier envoi : garde le jeton dans l'en-tête, comme le navigateur.</summary>
    private static async Task<JsonElement> Ouvrir(HttpClient http, object corps, string route = "/messages")
    {
        var recu = await Lire(await http.PostAsJsonAsync(Chat + route, corps));
        http.DefaultRequestHeaders.Remove("X-Discussion");
        http.DefaultRequestHeaders.Add("X-Discussion", recu.GetProperty("jeton").GetString());
        return recu;
    }

    private static JsonElement Dernier(JsonElement discussion) => discussion.GetProperty("messages").EnumerateArray().Last();
    private static string Texte(JsonElement message) => message.GetProperty("texte").GetString()!;
    private static string? Action(JsonElement message) => message.GetProperty("action").GetString();

    private static MultipartFormDataContent Photo(byte[] octets) =>
        new() { { new ByteArrayContent(octets) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } }, "photo", "photo.jpg" } };

    private async Task<DiscussionSite> EnBase(HttpClient http)
    {
        var jeton = http.DefaultRequestHeaders.GetValues("X-Discussion").Single();
        var hache = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(jeton)));
        await using var db = baseDeTest.CreerContexte();
        return await db.DiscussionsSite.AsNoTracking().SingleAsync(d => d.JetonHache == hache);
    }

    [Fact]
    public async Task Les_raccourcis_repondent_sans_appeler_l_ia()
    {
        var modele = new ModeleFactice(_ => throw new InvalidOperationException("l'IA ne doit pas être appelée"));
        using var factory = Fabrique(modele);
        var http = factory.CreateClient();

        var prix = await Ouvrir(http, new { raccourci = "Prix" });
        Assert.Contains("Polissage", Texte(Dernier(prix)));
        var adresse = await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { raccourci = "Adresse" }));
        Assert.Contains("Horaires", Texte(Dernier(adresse)));
        var rdv = await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { raccourci = "Rdv" }));
        Assert.Equal("Reserver", Action(Dernier(rdv)));
        var devis = await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { raccourci = "Devis" }));
        Assert.Equal("Coordonnees", Action(Dernier(devis)));

        Assert.Equal(0, modele.Appels);
        Assert.Equal(JsonValueKind.Null, devis.GetProperty("jeton").ValueKind); // le jeton n'est rendu qu'à l'ouverture
        Assert.Equal(8, devis.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task Le_texte_de_l_ia_part_s_il_ne_contient_aucun_fait()
    {
        using var factory = Fabrique(new ModeleFactice(_ => ModeleFactice.Texte("Bonjour ! Quelle est votre voiture ?")));
        var recu = await Ouvrir(factory.CreateClient(), new { texte = "Salem" });
        Assert.Equal("Bonjour ! Quelle est votre voiture ?", Texte(Dernier(recu)));
        Assert.False(recu.GetProperty("suivre").GetBoolean());
    }

    [Fact]
    public async Task Un_prix_invente_est_bloque_et_le_garage_prend_le_relais()
    {
        using var factory = Fabrique(new ModeleFactice(_ => ModeleFactice.Texte("Le polissage coûte 50 DT.")));
        var http = factory.CreateClient();
        var recu = await Ouvrir(http, new { texte = "Prix du polissage ?" });

        Assert.DoesNotContain("50", Texte(Dernier(recu)));
        Assert.Equal("Coordonnees", Action(Dernier(recu)));
        var d = await EnBase(http);
        Assert.True(d.AttendReponse);
        Assert.Equal(StatutConversation.ATraiter, d.Statut);
        Assert.Empty(_envoi.Modeles); // sans numéro, on ne dérange pas le gérant sur WhatsApp
    }

    [Fact]
    public async Task Ia_en_panne_ou_plafond_atteint_le_visiteur_peut_laisser_son_numero()
    {
        using (var panne = Fabrique(new ModeleFactice(_ => throw new HttpRequestException("modèle injoignable"))))
            Assert.Equal("Coordonnees", Action(Dernier(await Ouvrir(panne.CreateClient(), new { texte = "Bonjour" }))));

        var modele = new ModeleFactice(_ => ModeleFactice.Texte("Bonjour !"));
        using var plafond = Fabrique(modele, quota: 1);
        var http = plafond.CreateClient();
        Assert.Equal("Bonjour !", Texte(Dernier(await Ouvrir(http, new { texte = "Bonjour" }))));
        Assert.Equal("Coordonnees", Action(Dernier(await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { texte = "Encore" })))));
        Assert.Equal(1, modele.Appels);
    }

    [Fact]
    public async Task Un_visiteur_ne_peut_pas_faire_parler_l_assistant_d_une_voiture()
    {
        var modele = new ModeleFactice(_ => ModeleFactice.Outil("ma_voiture"), _ => ModeleFactice.Texte("Bonjour !"));
        using var factory = Fabrique(modele);
        var recu = await Ouvrir(factory.CreateClient(), new { texte = "Où en est la voiture 123 TU 4567 ?" });

        Assert.DoesNotContain(modele.Outils!, o => o.Nom is "ma_voiture" or "mes_rendez_vous" or "demander_rdv");
        Assert.StartsWith("Outil inconnu", ModeleFactice.DernierResultat(modele.Historiques[^1]));
        Assert.Equal("Bonjour !", Texte(Dernier(recu)));
    }

    [Fact]
    public async Task Un_client_connecte_voit_seulement_sa_voiture()
    {
        using var factory = Fabrique(new ModeleFactice(_ => ModeleFactice.Outil("ma_voiture"), _ => ModeleFactice.Texte("fini")));
        var telephone = ApiFactory.NumeroAuHasard();
        var http = await factory.ClientConnecteAsync(telephone);
        await using (var db = baseDeTest.CreerContexte())
        {
            var client = await db.Clients.SingleAsync(c => c.Telephone == telephone);
            var autre = new Client { Telephone = ApiFactory.NumeroAuHasard(), CreeLe = DateTimeOffset.UtcNow };
            db.Clients.Add(autre);
            foreach (var (c, plaque) in new[] { (client, "555 TU 5555"), (autre, "666 TU 6666") })
                db.Passages.Add(new Passage
                {
                    ClientId = c.Id, Vehicule = new Vehicule { ClientId = c.Id, Immatriculation = plaque }, Travaux = "Lavage",
                    Etape = EtapePassage.EnCours, RecueLe = DateTimeOffset.UtcNow,
                });
            await db.SaveChangesAsync();
        }

        var texte = Texte(Dernier(await Ouvrir(http, new { texte = "Où en est ma voiture ?" })));
        Assert.Contains("555 TU 5555", texte);
        Assert.DoesNotContain("666 TU 6666", texte);
        Assert.True((await EnBase(http)).TelephoneVerifie);
    }

    [Fact]
    public async Task Devis_avec_photo_transmis_au_garage_qui_repond_dans_le_chat()
    {
        using var factory = Fabrique();
        var http = factory.CreateClient();
        await Ouvrir(http, new { raccourci = "Devis" });
        await Lire(await http.PostAsync($"{Chat}/photos", Photo(Jpeg)));
        var apresPhoto = await Lire(await http.PostAsync($"{Chat}/photos", Photo(Jpeg)));
        // Deux photos, une seule réponse, et le formulaire reste en dernier.
        Assert.Single(apresPhoto.GetProperty("messages").EnumerateArray(), m => Texte(m) == AssistantSite.PhotoSansNumero);
        Assert.Equal("Coordonnees", Action(Dernier(apresPhoto)));

        var recu = await Lire(await http.PostAsJsonAsync($"{Chat}/coordonnees",
            new { nom = "Sami", telephone = "22 123 456", voiture = "Golf 8", besoin = "Rayures\nsur la portière" }));
        Assert.Contains("22 123 456", Texte(Dernier(recu)));
        var alerte = Assert.Single(_envoi.Modeles);
        Assert.Equal(("message_site", ApiFactory.TelephoneGerant), (alerte.Modele, alerte.Telephone));
        Assert.Equal(["Sami", "+21622123456", "Rayures sur la portière Voiture : Golf 8"], alerte.Parametres);

        var id = (await EnBase(http)).Id;
        var gerant = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var detail = await gerant.GetFromJsonAsync<JsonElement>($"{Garage}/{id}");
        Assert.True(detail.GetProperty("discussion").GetProperty("attendReponse").GetBoolean());
        Assert.False(detail.GetProperty("discussion").GetProperty("telephoneVerifie").GetBoolean());
        var photo = detail.GetProperty("messages").EnumerateArray().First(m => m.GetProperty("photo").GetBoolean()).GetProperty("id").GetGuid();
        Assert.Equal(Jpeg, await gerant.GetByteArrayAsync($"{Garage}/photos/{photo}"));
        Assert.Equal(Jpeg, await http.GetByteArrayAsync($"{Chat}/photos/{photo}"));
        var intrus = factory.CreateClient();
        await Ouvrir(intrus, new { raccourci = "Adresse" });
        Assert.Equal(HttpStatusCode.NotFound, (await intrus.GetAsync($"{Chat}/photos/{photo}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PostAsJsonAsync($"{Garage}/{id}/reponse", new { texte = "120 DT, passez demain." })).StatusCode);
        var vu = await http.GetFromJsonAsync<JsonElement>(Chat);
        Assert.Equal("Gerant", Dernier(vu).GetProperty("auteur").GetString());

        // Le gérant a la main : l'assistant se tait et la discussion redevient à traiter.
        var suite = await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { texte = "D'accord merci" }));
        Assert.Equal("Client", Dernier(suite).GetProperty("auteur").GetString());
        Assert.True((await EnBase(http)).AttendReponse);
        Assert.Equal(2, _envoi.Modeles.Count);

        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PostAsync($"{Garage}/{id}/traitee", null)).StatusCode);
        var d = await EnBase(http);
        Assert.Equal((StatutConversation.Agent, false), (d.Statut, d.AttendReponse));
    }

    [Fact]
    public async Task Saisies_refusees()
    {
        using var factory = Fabrique();
        var http = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Chat)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Chat}/messages", new { texte = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Chat}/messages", new { texte = new string('a', 1001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Chat}/coordonnees", new { nom = "Sami", telephone = "12" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"{Chat}/photos", Photo([1, 2, 3, 4]))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(Garage)).StatusCode);
        var client = await factory.ClientConnecteAsync(ApiFactory.NumeroAuHasard());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Garage)).StatusCode);
    }

    [Fact]
    public async Task Trop_de_photos_refusees()
    {
        using var factory = Fabrique();
        var http = factory.CreateClient();
        await Ouvrir(http, new { raccourci = "Devis" });
        for (var i = 0; i < DiscussionSite.PhotosMaximum; i++)
            await Lire(await http.PostAsync($"{Chat}/photos", Photo(Jpeg)));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"{Chat}/photos", Photo(Jpeg))).StatusCode);
    }

    [Fact]
    public async Task L_assistant_coupe_laisse_les_raccourcis()
    {
        async Task Activer(bool active)
        {
            await using var db = baseDeTest.CreerContexte();
            await db.FonctionsActivables.Where(f => f.Cle == FonctionActivable.AssistantSite).ExecuteUpdateAsync(f => f.SetProperty(x => x.Active, active));
        }
        using var factory = Fabrique(new ModeleFactice(_ => ModeleFactice.Texte("Bonjour !")));
        var http = factory.CreateClient();
        await Activer(false);
        try
        {
            Assert.Equal("Coordonnees", Action(Dernier(await Ouvrir(http, new { texte = "Bonjour" }))));
            Assert.Contains("Horaires", Texte(Dernier(await Lire(await http.PostAsJsonAsync($"{Chat}/messages", new { raccourci = "Adresse" })))));
        }
        finally
        {
            await Activer(true);
        }
    }
}
