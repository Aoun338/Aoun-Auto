using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class DroitsProfilsApiTests(BaseDeTestFixture baseDeTest)
{
    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };

    private static async Task<HttpClient> CompteAsync(ApiFactory factory, HttpClient admin, string role)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Test", role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

    [Fact]
    public async Task Acces_de_depart_comme_avant()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var droits = await admin.GetFromJsonAsync<JsonElement>("/api/admin/droits");
        var acces = droits.GetProperty("acces");

        Assert.Equal(["achats", "atelier", "caisse", "postes", "routines", "stock", "stock-sortir"], acces.GetProperty("employe").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(["qualite"], acces.GetProperty("qualite").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(21, (await admin.GetFromJsonAsync<string[]>("/api/moi/modules"))!.Length);
    }

    [Fact]
    public async Task Admin_ferme_et_ouvre_un_module_tout_de_suite()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await CompteAsync(factory, admin, "employe");
        var lavagiste = await CompteAsync(factory, admin, "lavagiste");
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync("/api/caisse/2026-12-14")).StatusCode);
            (await admin.PutAsJsonAsync("/api/admin/droits/employe/caisse", new { autorise = false })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/caisse/2026-12-14")).StatusCode);
            Assert.DoesNotContain("caisse", (await comptoir.GetFromJsonAsync<string[]>("/api/moi/modules"))!);

            Assert.Equal(HttpStatusCode.Forbidden, (await lavagiste.GetAsync("/api/gerant/passages")).StatusCode);
            (await admin.PutAsJsonAsync("/api/admin/droits/lavagiste/atelier", new { autorise = true })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.OK, (await lavagiste.GetAsync("/api/gerant/passages")).StatusCode);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/droits/employe/caisse", new { autorise = true })).EnsureSuccessStatusCode();
            (await admin.PutAsJsonAsync("/api/admin/droits/lavagiste/atelier", new { autorise = false })).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Seul_l_admin_regle_les_acces()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await CompteAsync(factory, admin, "gerant");

        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PutAsJsonAsync("/api/admin/droits/employe/caisse", new { autorise = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/droits/admin/caisse", new { autorise = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/droits/gerant/tarifs", new { autorise = true })).StatusCode);
    }
}
