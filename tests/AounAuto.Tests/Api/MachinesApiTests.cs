using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Api.Machines;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>La base est partagée : chaque test ne regarde que ses propres machines, puis les retire pour ne pas gêner la page du matin.</summary>
[Collection("Base")]
public class MachinesApiTests : IAsyncLifetime
{
    private readonly BaseDeTestFixture _baseDeTest;
    private static readonly byte[] Photo = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private readonly EnvoiFactice _envoi = new();
    // Un lundi passé au hasard (le 1er janvier 2024 est un lundi), 10 h à Tunis : les jetons émis ce jour-là restent valables.
    private readonly DateOnly _lundi;
    private readonly FakeTimeProvider _horloge;

    public MachinesApiTests(BaseDeTestFixture baseDeTest)
    {
        _baseDeTest = baseDeTest;
        _lundi = new DateOnly(2024, 1, 1).AddDays(7 * Random.Shared.Next(0, 90));
        _horloge = new(new DateTimeOffset(_lundi.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));
    }

    private ApiFactory Factory() => new(_baseDeTest, _horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = _baseDeTest.CreerContexte();
        await db.Machines.ExecuteUpdateAsync(m => m.SetProperty(x => x.Active, false));
    }

    private static async Task<HttpClient> CompteAsync(ApiFactory factory, HttpClient admin, string role, string nom)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom, role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

    private static async Task<Guid> AjouterAsync(HttpClient admin, string modele)
    {
        var reponse = await admin.PostAsJsonAsync("/api/admin/machines", new { modeles = new[] { modele } });
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ids")[0].GetGuid();
    }

    private static Task<JsonElement> FicheAsync(HttpClient client, Guid id) => client.GetFromJsonAsync<JsonElement>($"/api/machines/{id}");

    private static JsonElement Geste(JsonElement fiche, string libelle) =>
        fiche.GetProperty("taches").EnumerateArray().Single(t => t.GetProperty("libelle").GetString() == libelle);

    private static MultipartFormDataContent Formulaire(byte[]? photo = null, params (string Nom, string Valeur)[] champs)
    {
        var f = new MultipartFormDataContent { { new StringContent("1"), "version" } };
        foreach (var (nom, valeur) in champs)
            f.Add(new StringContent(valeur), nom);
        if (photo is not null)
            f.Add(new ByteArrayContent(photo), "photo", "photo.jpg");
        return f;
    }

    [Fact]
    public async Task L_equipe_coche_un_geste_une_fois_par_jour_et_peut_annuler()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ali = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var sami = await CompteAsync(factory, admin, "lavagiste", "Sami");
        var id = await AjouterAsync(admin, "haute-pression");
        var flexible = Geste(await FicheAsync(ali, id), "Regarder le flexible");
        Assert.Equal("AFaire", flexible.GetProperty("etat").GetString());
        var url = $"/api/machines/taches/{flexible.GetProperty("id").GetGuid()}/faite";

        Assert.Equal(HttpStatusCode.OK, (await ali.PostAsync(url, Formulaire())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await sami.PostAsync(url, Formulaire())).StatusCode);

        flexible = Geste(await FicheAsync(sami, id), "Regarder le flexible");
        Assert.Equal("Ali", flexible.GetProperty("faitePar").GetString());
        Assert.False(flexible.GetProperty("peutAnnuler").GetBoolean());
        var execution = flexible.GetProperty("executionId").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await sami.DeleteAsync($"/api/machines/executions/{execution}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ali.DeleteAsync($"/api/machines/executions/{execution}")).StatusCode);
        Assert.Equal("AFaire", Geste(await FicheAsync(ali, id), "Regarder le flexible").GetProperty("etat").GetString());
    }

    [Fact]
    public async Task Une_mesure_hors_limite_et_sa_photo_sont_gardees_et_signalees()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ali = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var id = await AjouterAsync(admin, "osmoseur");
        var url = $"/api/machines/taches/{Geste(await FicheAsync(ali, id), "Mesurer les sels en sortie").GetProperty("id").GetGuid()}/faite";

        Assert.Equal(HttpStatusCode.BadRequest, (await ali.PostAsync(url, Formulaire())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ali.PostAsync(url, Formulaire([1, 2, 3], ("mesure", "12")))).StatusCode);
        var reponse = await ali.PostAsync(url, Formulaire(Photo, ("mesure", "34,5")));
        Assert.True((await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("horsLimite").GetBoolean());

        var ligne = (await FicheAsync(ali, id)).GetProperty("historique")[0];
        Assert.Equal(34.5m, ligne.GetProperty("mesure").GetDecimal());
        Assert.Equal(Photo, await ali.GetByteArrayAsync($"/api/machines/fichiers/{ligne.GetProperty("photoId").GetGuid()}"));
        var liste = await ali.GetFromJsonAsync<JsonElement>("/api/machines");
        Assert.Contains(liste.GetProperty("horsLimite").EnumerateArray(), h => h.GetProperty("machineId").GetGuid() == id);
    }

    [Fact]
    public async Task Le_bouton_en_panne_previent_le_responsable_et_la_machine_repart()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ali = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var id = await AjouterAsync(admin, "pompe-puits");

        Assert.Equal(HttpStatusCode.BadRequest, (await ali.PostAsync($"/api/machines/{id}/panne", Formulaire())).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await ali.PostAsync($"/api/machines/{id}/panne", Formulaire(Photo, ("description", "Plus\nd'eau"), ("arretee", "true")))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ali.PostAsync($"/api/machines/{id}/panne", Formulaire(null, ("description", "encore")))).StatusCode);
        Assert.Contains(_envoi.Modeles, m => m.Modele == AlerteMachines.ModelePanne && m.Telephone == ApiFactory.TelephoneGerant
            && m.Parametres[1] == "Ali" && m.Parametres[2] == "Plus d'eau");

        var matin = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/matin");
        Assert.Equal("MachineEnPanne", matin.GetProperty("decisions")[0].GetProperty("sorte").GetString());
        var tableau = await admin.GetFromJsonAsync<JsonElement>("/api/admin/tableau-de-bord");
        Assert.Equal(1, tableau.GetProperty("aValider").GetProperty("machinesEnPanne").GetInt32());

        var panne = (await FicheAsync(ali, id)).GetProperty("panne").GetProperty("id").GetGuid();
        _horloge.Advance(TimeSpan.FromHours(3));
        Assert.Equal(HttpStatusCode.BadRequest, (await ali.PostAsJsonAsync($"/api/machines/pannes/{panne}/reparee", new { reparation = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ali.PostAsJsonAsync($"/api/machines/pannes/{panne}/reparee", new { reparation = "Pressostat changé" })).StatusCode);
        var fiche = await FicheAsync(ali, id);
        Assert.Equal(JsonValueKind.Null, fiche.GetProperty("panne").ValueKind);
        Assert.Equal("Pressostat changé", fiche.GetProperty("pannes")[0].GetProperty("reparation").GetString());
    }

    [Fact]
    public async Task Un_retard_est_annonce_une_seule_fois_a_l_admin()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await AjouterAsync(admin, "cuves");
        _horloge.Advance(TimeSpan.FromDays(9)); // mercredi : le geste de la semaine est en retard de 2 jours

        async Task Lancer()
        {
            using var portee = factory.Services.CreateScope();
            await portee.ServiceProvider.GetRequiredService<AlerteMachines>().RetardsAsync(CancellationToken.None);
        }
        await Lancer();
        await Lancer();
        var alerte = Assert.Single(_envoi.Modeles, m => m.Modele == AlerteMachines.ModeleRetard);
        Assert.Equal(ApiFactory.TelephoneGerant, alerte.Telephone);
        Assert.Contains("vérifier le niveau et le couvercle", alerte.Parametres[1]);
        Assert.Equal("EnRetard", Geste(await FicheAsync(admin, id), "Vérifier le niveau et le couvercle").GetProperty("etat").GetString());
    }

    [Fact]
    public async Task L_admin_seul_regle_les_machines_et_deux_osmoseurs_ont_deux_noms()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await CompteAsync(factory, admin, "gerant", "Sami");
        var apprenti = await CompteAsync(factory, admin, "apprenti", "Yassine");
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsJsonAsync("/api/admin/machines", new { modeles = new[] { "cuves" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await apprenti.GetAsync("/api/machines")).StatusCode);

        var un = await AjouterAsync(admin, "osmoseur");
        var deux = await AjouterAsync(admin, "osmoseur");
        Assert.NotEqual((await FicheAsync(admin, un)).GetProperty("nom").GetString(), (await FicheAsync(admin, deux)).GetProperty("nom").GetString());

        // Fréquence changée, geste ajouté, numéro du technicien visible par l'équipe, prix caché au gérant.
        var geste = Geste(await FicheAsync(admin, un), "Changer les filtres").GetProperty("id").GetGuid();
        (await admin.PutAsJsonAsync($"/api/admin/machines/taches/{geste}", new { libelle = "Changer les filtres", faitPar = "Technicien", nombre = 6, unite = "Mois", prochaine = _lundi.AddMonths(6).ToString("yyyy-MM-dd") })).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync($"/api/admin/machines/{un}/taches", new { libelle = "Nettoyer autour", faitPar = "Equipe", nombre = 2, unite = "Semaine" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/admin/machines/{un}", new { nom = "Osmoseur principal " + un, technicien1 = "Hatem", telephone1 = "22 000 000", prixAchat = 3000 })).EnsureSuccessStatusCode();
        var fiche = await FicheAsync(gerant, un);
        Assert.Equal(6, Geste(fiche, "Changer les filtres").GetProperty("nombre").GetInt32());
        Assert.Equal(_lundi.AddDays(14).ToString("yyyy-MM-dd"), Geste(fiche, "Nettoyer autour").GetProperty("echeance").GetString());
        Assert.Equal("22 000 000", fiche.GetProperty("telephone1").GetString());
        Assert.Equal(JsonValueKind.Null, fiche.GetProperty("prixAchat").ValueKind);

        // Notice PDF remplacée : l'ancienne n'est plus servie.
        async Task<Guid> Notice()
        {
            var f = new MultipartFormDataContent { { new ByteArrayContent("%PDF-1.4 test"u8.ToArray()), "fichier", "notice.pdf" } };
            (await admin.PostAsync($"/api/admin/machines/{un}/fichier?notice=true", f)).EnsureSuccessStatusCode();
            return (await FicheAsync(admin, un)).GetProperty("noticeId").GetGuid();
        }
        var ancienne = await Notice();
        var nouvelle = await Notice();
        Assert.Equal(HttpStatusCode.NotFound, (await gerant.GetAsync($"/api/machines/fichiers/{ancienne}")).StatusCode);
        Assert.Equal("application/pdf", (await gerant.GetAsync($"/api/machines/fichiers/{nouvelle}")).Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Le_cout_vient_des_achats_et_reste_cache_au_lavagiste()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ali = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var id = await AjouterAsync(admin, "compresseur");
        (await admin.PutAsJsonAsync($"/api/admin/machines/{id}", new { nom = "Compresseur " + id, prixAchat = 1000 })).EnsureSuccessStatusCode();

        async Task<Guid> Acheter(decimal prix, Guid? machineId)
        {
            var achat = new { date = _lundi.ToString("yyyy-MM-dd"), categorieId = 5, lignes = new[] { new { libelle = "Réparation", quantite = 1, prixUnitaireHt = prix, tauxTva = 0 } },
                timbre = 0, payePar = "Garage", modePaiement = "EspecesHorsCaisse", paye = true, confirmerDoublon = true, machineId };
            var r = await admin.PostAsync("/api/achats", new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } });
            Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
            return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        await Acheter(150, id);
        var relie = await Acheter(100, null);
        (await admin.PutAsJsonAsync($"/api/achats/{relie}/machine", new { machineId = id })).EnsureSuccessStatusCode();
        var annule = await Acheter(999, id);
        (await admin.PostAsJsonAsync($"/api/achats/{annule}/annuler", new { motif = "erreur" })).EnsureSuccessStatusCode();

        var cout = (await FicheAsync(admin, id)).GetProperty("cout");
        Assert.Equal(250m, cout.GetProperty("douzeMois").GetDecimal());
        Assert.Equal(25, cout.GetProperty("part").GetInt32());
        Assert.Equal(JsonValueKind.Null, (await FicheAsync(ali, id)).GetProperty("cout").ValueKind);
    }
}
