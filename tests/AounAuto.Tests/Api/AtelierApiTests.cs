using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class AtelierApiTests(BaseDeTestFixture baseDeTest)
{
    private ApiFactory Factory(IEnvoiWhatsApp envoi) => new(baseDeTest)
    {
        Remplacements = services => services.AddSingleton(envoi),
    };

    private static async Task<HttpClient> ClientGerant(ApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(client, ApiFactory.TelephoneGerant));
        return client;
    }

    private static string NouveauNumero() => $"9{Random.Shared.Next(1000000, 9999999)}";

    /// <summary>Crée un passage par l'API ; renvoie son id.</summary>
    private static async Task<Guid> CreerPassage(HttpClient client, string telephone, decimal? montant = null)
    {
        var reponse = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone, nom = "Sami", immatriculation = "123 TU 4567", modele = "Clio", travaux = "Lavage complet", montantTtc = montant,
            poste = "Mecanique", dureeMinutes = 90,
        });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Simule un message du client il y a <paramref name="age"/> (ouvre ou non la fenêtre de 24 h).</summary>
    private async Task MessageClientIlYA(string telephoneE164, TimeSpan age)
    {
        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == telephoneE164);
        var le = DateTimeOffset.UtcNow - age;
        db.Conversations.Add(new Conversation { ClientId = client.Id, DernierMessageLe = le, DernierMessageClientLe = le });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Creer_passage_nouveau_client()
    {
        using var factory = Factory(new EnvoiFactice());
        var numero = NouveauNumero();

        await CreerPassage(await ClientGerant(factory), numero);

        await using var db = baseDeTest.CreerContexte();
        var passage = await db.Passages.Include(p => p.Vehicule).Include(p => p.Client).SingleAsync(p => p.Client.Telephone == "+216" + numero);
        Assert.Equal(EtapePassage.Recue, passage.Etape);
        Assert.Equal("123 TU 4567", passage.Vehicule.Immatriculation);
        Assert.Equal("Sami", passage.Client.Nom);
    }

    [Fact]
    public async Task Texte_trop_long_refuse_avec_un_message_et_pas_une_erreur_500()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);

        var reponse = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = NouveauNumero(), immatriculation = new string('A', 31), travaux = "Lavage", poste = "Lavage", dureeMinutes = 30,
        });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Contains("trop long", (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("erreur").GetString());
    }

    [Fact]
    public async Task Poste_et_fin_prevue_enregistres_puis_prolonges()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero());

        async Task<Passage> Lire()
        {
            await using var db = baseDeTest.CreerContexte();
            return await db.Passages.AsNoTracking().SingleAsync(p => p.Id == id);
        }
        var passage = await Lire();
        Assert.Equal(AounAuto.Domain.Garage.TypePoste.Mecanique, passage.Poste);
        Assert.Equal(90, (passage.FinPrevueLe - passage.RecueLe).TotalMinutes, 0.1);

        var avant = DateTimeOffset.UtcNow;
        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/fin-prevue", new { dureeMinutes = 240 });
        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        Assert.InRange((await Lire()).FinPrevueLe, avant.AddMinutes(239), avant.AddMinutes(242));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/fin-prevue", new { dureeMinutes = 0 })).StatusCode);

        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete", montantTtc = 30m });
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/fin-prevue", new { dureeMinutes = 30 })).StatusCode);
    }

    [Theory]
    [InlineData(null, 60)]
    [InlineData("Lavage", null)]
    [InlineData("Lavage", 0)]
    [InlineData("Lavage", 50000)]
    [InlineData(9, 60)]
    public async Task Poste_ou_duree_invalide_400(object? poste, int? dureeMinutes)
    {
        using var factory = Factory(new EnvoiFactice());

        var reponse = await (await ClientGerant(factory)).PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = NouveauNumero(), immatriculation = "1 TU 1", travaux = "Lavage", poste, dureeMinutes,
        });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Prete_sans_montant_400()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero());

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Prete_dans_24h_texte_libre()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var numero = NouveauNumero();
        var id = await CreerPassage(client, numero);
        await MessageClientIlYA("+216" + numero, TimeSpan.FromHours(2));

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete", montantTtc = 35m });

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal("texte", (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("envoiWhatsApp").GetString());
        var (telephone, texte) = Assert.Single(envoi.Envoyes);
        Assert.Equal("+216" + numero, telephone);
        Assert.Contains("123 TU 4567", texte);
        Assert.Contains("35", texte);
        Assert.Empty(envoi.Modeles);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(EtapePassage.Prete, (await db.Passages.SingleAsync(p => p.Id == id)).Etape);
    }

    [Fact]
    public async Task Prete_apres_24h_modele()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var numero = NouveauNumero();
        var id = await CreerPassage(client, numero, 60m);

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Equal("modele", (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("envoiWhatsApp").GetString());
        var modele = Assert.Single(envoi.Modeles);
        Assert.Equal("voiture_prete", modele.Modele);
        Assert.Equal(["Sami", "123 TU 4567", "60,000"], modele.Parametres);
        Assert.Empty(envoi.Envoyes);
    }

    [Fact]
    public async Task Echec_envoi_etape_enregistree()
    {
        using var factory = Factory(new EnvoiEnPanne());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 20m);

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.StartsWith("échec", (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("envoiWhatsApp").GetString());
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(EtapePassage.Prete, (await db.Passages.SingleAsync(p => p.Id == id)).Etape);
    }

    [Fact]
    public async Task Liste_des_voitures_en_cours()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero());

        var liste = await client.GetFromJsonAsync<JsonElement[]>("/api/gerant/passages");

        var passage = liste!.Single(p => p.GetProperty("id").GetGuid() == id);
        Assert.Equal("Recue", passage.GetProperty("etape").GetString());
        Assert.Equal("123 TU 4567", passage.GetProperty("immatriculation").GetString());
    }

    [Fact]
    public async Task Sans_jeton_401()
    {
        using var factory = Factory(new EnvoiFactice());

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/gerant/passages")).StatusCode);
    }

    [Fact]
    public async Task Employe_comptoir_accede_a_l_atelier()
    {
        using var factory = Factory(new EnvoiFactice());
        const string telephone = "+21699000005";
        using (var scope = factory.Services.CreateScope())
        {
            var utilisateurs = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<AounAuto.Infrastructure.Comptes.Utilisateur>>();
            if (await utilisateurs.FindByNameAsync(telephone) is null)
            {
                var employe = new AounAuto.Infrastructure.Comptes.Utilisateur { UserName = telephone, PhoneNumber = telephone, NomAffiche = "Employé" };
                await utilisateurs.CreateAsync(employe);
                await utilisateurs.AddToRoleAsync(employe, AounAuto.Domain.Comptes.Roles.Employe);
            }
        }
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(client, telephone));

        // Le comptoir (rôle employé) tient l'atelier et la caisse depuis la conception de la caisse (09/12/2026).
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/gerant/passages")).StatusCode);
    }

    [Fact]
    public async Task Double_clic_sur_prete_un_seul_message()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 35m);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })));

        Assert.Equal(1, envoi.Envoyes.Count + envoi.Modeles.Count);
    }

    [Fact]
    public async Task Montant_change_apres_prete_400()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 35m);
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee", montantTtc = 40m });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(35m, (await db.Passages.SingleAsync(p => p.Id == id)).MontantTtc);
    }

    [Fact]
    public async Task Prete_sans_montant_rien_envoye_ni_change()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero());

        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Empty(envoi.Envoyes);
        Assert.Empty(envoi.Modeles);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(EtapePassage.Recue, (await db.Passages.SingleAsync(p => p.Id == id)).Etape);
    }

    [Fact]
    public async Task Etape_inconnue_400()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 35m);

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = 7 });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    private async Task<Passage> LirePassage(Guid id)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.Passages.AsNoTracking().SingleAsync(p => p.Id == id);
    }

    [Fact]
    public async Task Payee_depuis_recue_400()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 30m);

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        var passage = await LirePassage(id);
        Assert.Equal(EtapePassage.Recue, passage.Etape);
        Assert.Null(passage.PayeeLe);
    }

    [Fact]
    public async Task Payee_double_clic_garde_la_premiere_heure()
    {
        var horloge = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        using var factory = new ApiFactory(baseDeTest, horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 30m);
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });
        var premiere = (await LirePassage(id)).PayeeLe;

        horloge.Advance(TimeSpan.FromMinutes(5));
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });

        Assert.NotNull(premiere);
        Assert.Equal(premiere, (await LirePassage(id)).PayeeLe);
    }

    [Fact]
    public async Task Payee_ne_revient_pas_en_cours()
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 30m);
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "EnCours" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal(EtapePassage.Payee, (await LirePassage(id)).Etape);
    }

    [Fact]
    public async Task Admin_annule_un_paiement()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var client = await ClientGerant(factory);
        var id = await CreerPassage(client, NouveauNumero(), 30m);
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });
        await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });
        var envoyesAvant = envoi.Envoyes.Count + envoi.Modeles.Count;

        var reponse = await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var passage = await LirePassage(id);
        Assert.Equal(EtapePassage.Prete, passage.Etape);
        Assert.Null(passage.PayeeLe);
        Assert.Equal(envoyesAvant, envoi.Envoyes.Count + envoi.Modeles.Count);
    }

    [Theory]
    [InlineData("VW Golf 8", null, "Compacte", "img/vehicules/vw-golf-8")]
    [InlineData("Golf 8", 4, "SUV", "img/vehicules/vw-golf-8")]
    [InlineData("Clio", 1, "Petite citadine", "img/vehicules/renault-clio")]
    [InlineData("Trabant 601", null, null, null)]
    public async Task Categorie_du_vehicule_choisie_ou_reconnue(string modele, int? categorieVehiculeId, string? categorieAttendue, string? photo)
    {
        using var factory = Factory(new EnvoiFactice());
        var client = await ClientGerant(factory);
        var immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}";

        var reponse = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = NouveauNumero(), immatriculation, modele, categorieVehiculeId, travaux = "Lavage", poste = "Lavage", dureeMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);

        var passages = await client.GetFromJsonAsync<JsonElement[]>("/api/gerant/passages");
        var passage = passages!.Single(p => p.GetProperty("immatriculation").GetString() == immatriculation);
        Assert.Equal(categorieAttendue, passage.GetProperty("categorieVehicule").GetString());
        Assert.Equal(photo, passage.GetProperty("photo").GetString());
    }

    [Fact]
    public async Task Categorie_inconnue_400()
    {
        using var factory = Factory(new EnvoiFactice());

        var reponse = await (await ClientGerant(factory)).PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = NouveauNumero(), immatriculation = "2 TU 2", categorieVehiculeId = 999, travaux = "Lavage", poste = "Lavage", dureeMinutes = 30,
        });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }
}
