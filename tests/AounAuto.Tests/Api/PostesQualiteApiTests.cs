using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Api.Equipe;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class PostesQualiteApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly EnvoiFactice _envoi = new();

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private static async Task<HttpClient> CompteAsync(ApiFactory factory, HttpClient admin, string role, string nom)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom, role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

    private static async Task<Guid> PassageAsync(HttpClient admin, string poste)
    {
        var reponse = await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = $"9{Random.Shared.Next(1000000, 9999999)}", nom = "Sami", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            modele = "Clio", travaux = "Travaux", montantTtc = 40m, poste, dureeMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<List<Guid>> VoituresAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("voitures").EnumerateArray()
        .Select(v => v.GetProperty("id").GetGuid()).ToList();

    [Fact]
    public async Task Admin_cree_les_quatre_nouveaux_profils()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        foreach (var (role, libelle) in new[] { ("lavagiste", "Lavagiste"), ("mecanicien", "Mécanicien"), ("apprenti", "Apprenti"), ("qualite", "Contrôle qualité") })
        {
            var numero = ApiFactory.NumeroAuHasard();
            (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "X", role })).EnsureSuccessStatusCode();
            var comptes = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/comptes");
            Assert.Equal(libelle, comptes.EnumerateArray().Single(c => c.GetProperty("telephone").GetString() == numero).GetProperty("role").GetString());
        }
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = ApiFactory.NumeroAuHasard(), nom = "X", role = "admin" })).StatusCode);
    }

    [Fact]
    public async Task Chaque_profil_voit_son_poste_et_rien_d_autre()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var lavage = await PassageAsync(admin, "Lavage");
        var mecanique = await PassageAsync(admin, "Mecanique");
        var lavagiste = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var mecanicien = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var apprenti = await CompteAsync(factory, admin, "apprenti", "Yassine");
        var qualite = await CompteAsync(factory, admin, "qualite", "Nour");

        Assert.Contains(lavage, await VoituresAsync(lavagiste));
        Assert.DoesNotContain(mecanique, await VoituresAsync(lavagiste));
        Assert.Contains(mecanique, await VoituresAsync(mecanicien));
        Assert.DoesNotContain(lavage, await VoituresAsync(mecanicien));
        Assert.Contains(lavage, await VoituresAsync(apprenti));

        // L'apprenti regarde sans changer l'avancement ; le lavagiste ne touche pas la mécanique.
        Assert.Equal(HttpStatusCode.Forbidden, (await apprenti.PostAsync($"/api/poste/voitures/{lavage}/commencer", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await lavagiste.PostAsync($"/api/poste/voitures/{mecanique}/commencer", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await lavagiste.PostAsync($"/api/poste/voitures/{lavage}/commencer", null)).StatusCode);

        // Pas d'atelier complet (noms, téléphones, montants), ni de caisse, pour les postes et le contrôle.
        foreach (var c in new[] { lavagiste, mecanicien, apprenti, qualite })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/gerant/passages")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/gerant/acces-mecanique")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await qualite.GetAsync("/api/poste")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await lavagiste.GetAsync("/api/qualite/voitures")).StatusCode);
    }

    [Fact]
    public async Task Lavagiste_demande_la_mecanique_et_le_gerant_accepte_pour_la_journee()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var mecanique = await PassageAsync(admin, "Mecanique");
        var lavagiste = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var gerant = await CompteAsync(factory, admin, "gerant", "Sami");

        var reponse = await lavagiste.PostAsJsonAsync("/api/poste/acces-mecanique", new { motif = "Karim est malade" });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var id = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Contains(_envoi.Modeles, m => m.Modele == PosteEndpoints.ModeleDemandeAcces && m.Telephone == ApiFactory.TelephoneGerant
            && m.Parametres[1] == "Karim est malade");
        Assert.Equal(HttpStatusCode.Conflict, (await lavagiste.PostAsJsonAsync("/api/poste/acces-mecanique", new { motif = "encore" })).StatusCode);
        Assert.DoesNotContain(mecanique, await VoituresAsync(lavagiste));

        Assert.Equal(HttpStatusCode.OK, (await gerant.PutAsJsonAsync($"/api/gerant/acces-mecanique/{id}", new { decision = "accepter" })).StatusCode);
        Assert.Contains(mecanique, await VoituresAsync(lavagiste));
        Assert.Equal("Acceptee", (await lavagiste.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("accesMecanique").GetProperty("statut").GetString());

        Assert.Equal(HttpStatusCode.OK, (await gerant.PutAsJsonAsync($"/api/gerant/acces-mecanique/{id}", new { decision = "retirer" })).StatusCode);
        Assert.DoesNotContain(mecanique, await VoituresAsync(lavagiste));
        Assert.Equal(HttpStatusCode.Conflict, (await gerant.PutAsJsonAsync($"/api/gerant/acces-mecanique/{id}", new { decision = "accepter" })).StatusCode);
    }

    [Fact]
    public async Task Controle_qualite_retouche_puis_valide_avant_prete()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var passage = await PassageAsync(admin, "Lavage");
        var lavagiste = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var qualite = await CompteAsync(factory, admin, "qualite", "Nour");
        (await admin.PutAsJsonAsync("/api/qualite/reglage", new { obligatoire = true })).EnsureSuccessStatusCode();
        try
        {
            // Sans contrôle réussi, pas de « prête ».
            Assert.Equal(HttpStatusCode.Conflict,
                (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete" })).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).StatusCode);
            var aControler = (await qualite.GetFromJsonAsync<JsonElement>("/api/qualite/voitures")).EnumerateArray()
                .Single(v => v.GetProperty("passageId").GetGuid() == passage);
            Assert.Equal("AControler", aControler.GetProperty("statut").GetString());
            Assert.Equal("Ali", aControler.GetProperty("demandePar").GetString());

            var fiche = await qualite.GetFromJsonAsync<JsonElement>($"/api/qualite/passages/{passage}");
            var points = fiche.GetProperty("points").EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
            Assert.True(points.Count >= 15, "Liste de lavage : remise + extérieur + intérieur");
            Assert.DoesNotContain(fiche.GetProperty("points").EnumerateArray(), p => p.GetProperty("section").GetString() == "Mécanique");

            // Un défaut : retour au poste.
            var reponses = points.Select((id, i) => new { pointId = id, resultat = i == 1 ? "NonConforme" : "Conforme", note = i == 1 ? "Coulure sur le hayon" : null });
            (await qualite.PutAsJsonAsync($"/api/qualite/passages/{passage}/reponses", new { reponses })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.BadRequest, (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/valider", new { })).StatusCode);
            (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/retouche", new { remarque = "Repasser au séchage" })).EnsureSuccessStatusCode();

            var voiture = (await lavagiste.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("voitures").EnumerateArray()
                .Single(v => v.GetProperty("id").GetGuid() == passage);
            Assert.Equal("ARetoucher", voiture.GetProperty("controle").GetString());
            Assert.Equal("Coulure sur le hayon", voiture.GetProperty("defauts")[0].GetProperty("note").GetString());

            // Retouche faite, second tour, tout est conforme.
            (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).EnsureSuccessStatusCode();
            var conformes = points.Select(id => new { pointId = id, resultat = "Conforme" });
            (await qualite.PutAsJsonAsync($"/api/qualite/passages/{passage}/reponses", new { reponses = conformes })).EnsureSuccessStatusCode();
            var validee = await (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/valider", new { })).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Valide", validee.GetProperty("voiture").GetProperty("statut").GetString());
            Assert.Equal(2, validee.GetProperty("voiture").GetProperty("tour").GetInt32());

            var atelier = (await admin.GetFromJsonAsync<JsonElement>("/api/gerant/passages")).EnumerateArray()
                .Single(p => p.GetProperty("id").GetGuid() == passage);
            Assert.Equal("Valide", atelier.GetProperty("controle").GetString());
            Assert.Equal("Nour", atelier.GetProperty("controlePar").GetString());
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await qualite.PutAsJsonAsync($"/api/qualite/passages/{passage}/reponses", new { reponses = conformes })).StatusCode);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/qualite/reglage", new { obligatoire = false })).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Admin_ajoute_un_point_a_la_liste()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var qualite = await CompteAsync(factory, admin, "qualite", "Nour");

        var reponse = await admin.PostAsJsonAsync("/api/qualite/points", new { section = "Detailing", libelle = "Jantes protégées à la céramique", postes = new[] { "Detailing" } });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var id = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.True(id >= 1000);
        Assert.Equal(HttpStatusCode.Forbidden, (await qualite.PostAsJsonAsync("/api/qualite/points", new { section = "X", libelle = "Y" })).StatusCode);
        (await admin.PutAsJsonAsync($"/api/qualite/points/{id}", new { actif = false })).EnsureSuccessStatusCode();
        var points = await admin.GetFromJsonAsync<JsonElement>("/api/qualite/points");
        Assert.False(points.EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == id).GetProperty("actif").GetBoolean());
        Assert.Equal(34, points.EnumerateArray().Count(p => p.GetProperty("id").GetInt32() < 1000 && !p.GetProperty("reception").GetBoolean()));
        Assert.Equal(12, points.EnumerateArray().Count(p => p.GetProperty("reception").GetBoolean()));
    }
}
