using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>
/// Chaque test se place sur un lundi que personne d'autre n'utilise (la base est partagée), à 10:00 heure de Tunis.
/// Les employés créés ont un nom unique : les listes contiennent aussi ceux des autres tests.
/// </summary>
[Collection("Base")]
public class PersonnelApiTests(BaseDeTestFixture baseDeTest)
{
    // Un lundi au hasard entre 2001 et 2023 (le 1er janvier 2001 est un lundi).
    private readonly DateOnly _lundi = new DateOnly(2001, 1, 1).AddDays(7 * Random.Shared.Next(0, 1100));

    private static string J(DateOnly jour) => jour.ToString("yyyy-MM-dd");

    private ApiFactory Factory() => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_lundi.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero)))
    {
        Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()),
    };

    private static async Task<Guid> EmployeAsync(HttpClient admin, string nom, string[] postes, decimal? salaire = null)
    {
        var reponse = await admin.PostAsJsonAsync("/api/personnel/employes", new { nom, postes, salaireMensuel = salaire });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<HttpClient> GerantAsync(ApiFactory factory, HttpClient admin)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Chef", role = "gerant" })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

    private static string Nom() => "Employé " + Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task Le_gerant_voit_l_equipe_sans_les_salaires()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var nom = Nom();
        var id = await EmployeAsync(admin, nom, ["Lavage", "Detailing"], 1200m);
        var gerant = await GerantAsync(factory, admin);

        var vuAdmin = (await admin.GetFromJsonAsync<JsonElement>("/api/personnel/employes")).EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == id);
        var vuGerant = (await gerant.GetFromJsonAsync<JsonElement>("/api/personnel/employes")).EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == id);

        Assert.Equal(1200m, vuAdmin.GetProperty("salaireMensuel").GetDecimal());
        Assert.Equal(JsonValueKind.Null, vuGerant.GetProperty("salaireMensuel").ValueKind);
        Assert.Equal(["Lavage", "Detailing"], vuGerant.GetProperty("postes").EnumerateArray().Select(p => p.GetString()!).ToArray());
    }

    [Fact]
    public async Task Le_gerant_ne_cree_pas_de_fiche_et_ne_voit_pas_le_bilan()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await GerantAsync(factory, admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsJsonAsync("/api/personnel/employes", new { nom = "X", postes = new[] { "Lavage" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync($"/api/personnel/mois/{_lundi.Year}/{_lundi.Month}")).StatusCode);
    }

    [Fact]
    public async Task Le_comptoir_n_a_pas_acces_au_personnel()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/personnel/employes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync($"/api/personnel/jour/{J(_lundi)}")).StatusCode);
    }

    [Fact]
    public async Task Planning_presence_et_postes_sans_personne()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await GerantAsync(factory, admin);
        var laveur = await EmployeAsync(admin, Nom(), ["Lavage"]);
        var mecano = await EmployeAsync(admin, Nom(), ["Mecanique"]);

        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PutAsJsonAsync($"/api/personnel/planning/{laveur}/{J(_lundi)}",
            new { poste = "Lavage", debut = "08:00:00", fin = "16:00:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PutAsJsonAsync($"/api/personnel/planning/{mecano}/{J(_lundi)}",
            new { poste = "Mecanique", debut = "09:00:00", fin = "18:00:00" })).StatusCode);
        // Le laveur ne fait pas de mécanique.
        Assert.Equal(HttpStatusCode.BadRequest, (await gerant.PutAsJsonAsync($"/api/personnel/planning/{laveur}/{J(_lundi.AddDays(1))}",
            new { poste = "Mecanique", debut = "08:00:00", fin = "16:00:00" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PutAsJsonAsync($"/api/personnel/presences/{laveur}/{J(_lundi)}",
            new { statut = "Present", arrivee = "08:00:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PutAsJsonAsync($"/api/personnel/presences/{mecano}/{J(_lundi)}",
            new { statut = "Absent", note = "Prévenu à 7 h" })).StatusCode);

        var journee = await gerant.GetFromJsonAsync<JsonElement>($"/api/personnel/jour/{J(_lundi)}");
        var postes = journee.GetProperty("postes").EnumerateArray().ToDictionary(p => p.GetProperty("poste").GetString()!);
        Assert.Equal(1, postes["Lavage"].GetProperty("presents").GetInt32());
        Assert.Equal(1, postes["Mecanique"].GetProperty("prevus").GetInt32());
        Assert.Equal(0, postes["Mecanique"].GetProperty("presents").GetInt32());
        var ligne = journee.GetProperty("employes").EnumerateArray().Single(e => e.GetProperty("employeId").GetGuid() == mecano);
        Assert.Equal("Absent", ligne.GetProperty("statut").GetString());
        Assert.Equal("Prévenu à 7 h", ligne.GetProperty("note").GetString());

        var semaine = await gerant.GetFromJsonAsync<JsonElement>($"/api/personnel/semaine/{J(_lundi.AddDays(3))}");
        Assert.Equal(J(_lundi), semaine.GetProperty("lundi").GetString());
        var cases = semaine.GetProperty("employes").EnumerateArray().Single(e => e.GetProperty("employeId").GetGuid() == laveur).GetProperty("jours");
        Assert.Equal("Lavage", cases[0].GetProperty("poste").GetString());
        Assert.Equal("Present", cases[0].GetProperty("statut").GetString());
        Assert.Equal(JsonValueKind.Null, cases[1].GetProperty("poste").ValueKind);
    }

    [Fact]
    public async Task Presence_future_seulement_pour_un_conge()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await EmployeAsync(admin, Nom(), ["Lavage"]);
        var demain = J(_lundi.AddDays(1));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/personnel/presences/{id}/{demain}", new { statut = "Present" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/personnel/presences/{id}/{demain}", new { statut = "Conge" })).StatusCode);
    }

    [Fact]
    public async Task Le_gerant_ne_change_ni_le_planning_passe_ni_les_vieilles_presences()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await GerantAsync(factory, admin);
        var id = await EmployeAsync(admin, Nom(), ["Lavage"]);
        var creneau = new { poste = "Lavage", debut = "08:00:00", fin = "16:00:00" };

        Assert.Equal(HttpStatusCode.BadRequest, (await gerant.PutAsJsonAsync($"/api/personnel/planning/{id}/{J(_lundi.AddDays(-1))}", creneau)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/personnel/planning/{id}/{J(_lundi.AddDays(-1))}", creneau)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PutAsJsonAsync($"/api/personnel/presences/{id}/{J(_lundi.AddDays(-7))}", new { statut = "Present" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await gerant.PutAsJsonAsync($"/api/personnel/presences/{id}/{J(_lundi.AddDays(-8))}", new { statut = "Present" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/personnel/presences/{id}/{J(_lundi.AddDays(-8))}", new { statut = "Present" })).StatusCode);
    }

    [Fact]
    public async Task Copier_la_semaine_sans_ecraser_ni_les_partis()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var reste = await EmployeAsync(admin, Nom(), ["Lavage"]);
        var part = await EmployeAsync(admin, Nom(), ["Lavage"]);
        var deja = await EmployeAsync(admin, Nom(), ["Detailing"]);
        foreach (var id in new[] { reste, part })
            (await admin.PutAsJsonAsync($"/api/personnel/planning/{id}/{J(_lundi)}", new { poste = "Lavage", debut = "08:00:00", fin = "16:00:00" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/personnel/planning/{deja}/{J(_lundi)}", new { poste = "Detailing", debut = "08:00:00", fin = "16:00:00" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/personnel/planning/{deja}/{J(_lundi.AddDays(7))}", new { poste = "Detailing", debut = "13:00:00", fin = "18:00:00" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/personnel/employes/{part}/actif", new { actif = false })).EnsureSuccessStatusCode();

        var copie = await admin.PostAsJsonAsync("/api/personnel/planning/copier", new { de = J(_lundi), vers = J(_lundi.AddDays(7)) });
        copie.EnsureSuccessStatusCode();

        var semaine = await admin.GetFromJsonAsync<JsonElement>($"/api/personnel/semaine/{J(_lundi.AddDays(7))}");
        JsonElement Lundi(Guid id) => semaine.GetProperty("employes").EnumerateArray().Single(e => e.GetProperty("employeId").GetGuid() == id).GetProperty("jours")[0];
        Assert.Equal("Lavage", Lundi(reste).GetProperty("poste").GetString());
        Assert.Equal("13:00:00", Lundi(deja).GetProperty("debut").GetString()); // pas écrasé
        Assert.DoesNotContain(semaine.GetProperty("employes").EnumerateArray(), e => e.GetProperty("employeId").GetGuid() == part);
    }

    [Fact]
    public async Task Bilan_du_mois_pour_l_admin()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await EmployeAsync(admin, Nom(), ["Lavage"], 1000m);
        (await admin.PutAsJsonAsync($"/api/personnel/planning/{id}/{J(_lundi)}", new { poste = "Lavage", debut = "08:00:00", fin = "16:00:00" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/personnel/presences/{id}/{J(_lundi)}", new { statut = "Retard", arrivee = "08:40:00" })).EnsureSuccessStatusCode();

        var bilans = await admin.GetFromJsonAsync<JsonElement>($"/api/personnel/mois/{_lundi.Year}/{_lundi.Month}");
        var bilan = bilans.EnumerateArray().Single(b => b.GetProperty("employeId").GetGuid() == id);
        Assert.Equal(1000m, bilan.GetProperty("salaireMensuel").GetDecimal());
        Assert.Equal(1, bilan.GetProperty("bilan").GetProperty("joursTravailles").GetInt32());
        Assert.Equal(1, bilan.GetProperty("bilan").GetProperty("retards").GetInt32());
        Assert.Equal(8, bilan.GetProperty("bilan").GetProperty("heuresPrevues").GetDouble());
    }
}
