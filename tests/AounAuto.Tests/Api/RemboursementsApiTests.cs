using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Remboursements des achats payés de sa poche et paiements des factures « à payer ». Un jour passé à part par test, 14:00 à Tunis.</summary>
[Collection("Base")]
public class RemboursementsApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private readonly EnvoiFactice _envoi = new();
    private string Jour => _jour.ToString("yyyy-MM-dd");

    private ApiFactory Factory() => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(13)))
    {
        Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi),
    };

    private static async Task<Guid> Id(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Un achat hors stock de 100 DT HT à 19 % sans timbre : 119,000 DT TTC.</summary>
    private async Task<Guid> AcheterAsync(HttpClient client, string payePar, string mode, bool paye = true, bool demander = false)
    {
        var fournisseur = await Id(await client.PostAsJsonAsync("/api/achats/fournisseurs", new { nom = "Fournisseur " + Guid.NewGuid().ToString("N")[..8] }));
        var achat = new
        {
            fournisseurId = fournisseur, date = Jour, numeroFacture = "F-" + Guid.NewGuid().ToString("N")[..6], categorieId = 1,
            lignes = new[] { new { produitId = (Guid?)null, libelle = "Pièces", quantite = 1m, prixUnitaireHt = 100m, tauxTva = 19m, remise = 0m } },
            timbre = 0m, payePar, modePaiement = mode, paye, demanderRemboursement = demander,
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        return await Id(await client.PostAsync("/api/achats", formulaire));
    }

    private static Task<JsonElement> SuiviAsync(HttpClient client, Guid achatId) => client.GetFromJsonAsync<JsonElement>($"/api/achats/{achatId}/suivi");

    private static async Task<HttpClient> ComptoirAsync(ApiFactory factory, HttpClient admin)
    {
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        return await factory.ClientConnecteAsync(numero);
    }

    private object Versement(decimal montant, string mode) => new { montant, jour = Jour, mode };

    [Fact]
    public async Task Achat_paye_de_sa_poche_demande_approuve_verse_en_deux_fois_puis_un_versement_annule()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);

        // Le comptoir saisit un achat payé par le propriétaire avec sa carte : la demande part avec l'achat, l'admin est prévenu.
        var achatId = await AcheterAsync(comptoir, "Proprietaire", "Carte", demander: true);
        var demande = (await SuiviAsync(comptoir, achatId)).GetProperty("remboursement");
        Assert.Equal("Soumise", demande.GetProperty("statut").GetString());
        Assert.Equal(119m, demande.GetProperty("montantDemande").GetDecimal());
        Assert.Contains(_envoi.Modeles, m => m.Modele == "demande_remboursement" && m.Parametres[1] == "119.000");
        var id = demande.GetProperty("id").GetGuid();

        // Le comptoir ne décide pas ; une deuxième demande sur le même achat est refusée.
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync($"/api/remboursements/{id}/approuver", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await comptoir.PostAsJsonAsync($"/api/achats/{achatId}/remboursement", new { })).StatusCode);

        // L'admin approuve 100 DT sur 119 (son propre achat : auto-approuvé), verse 60 DT de la caisse puis 40 DT par carte.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/approuver", new { montant = 100m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/versements", Versement(60m, "EspecesCaisse"))).StatusCode);
        var caisse = await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        Assert.Contains(caisse.GetProperty("depenses").EnumerateArray(),
            d => d.GetProperty("montant").GetDecimal() == 60m && d.GetProperty("achatId").GetGuid() == achatId);

        var trop = await admin.PostAsJsonAsync($"/api/remboursements/{id}/versements", Versement(41m, "Carte"));
        Assert.Equal(HttpStatusCode.BadRequest, trop.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/versements", Versement(40m, "Carte"))).StatusCode);

        var suivi = await SuiviAsync(admin, achatId);
        demande = suivi.GetProperty("remboursement");
        Assert.Equal("Remboursee", demande.GetProperty("statut").GetString());
        Assert.True(demande.GetProperty("autoApprouvee").GetBoolean());
        Assert.Equal(0m, demande.GetProperty("reste").GetDecimal());

        // Le versement en espèces est annulé : jamais effacé, sa dépense quitte la caisse, la demande redevient en partie remboursée.
        var especes = demande.GetProperty("versements").EnumerateArray().Single(v => v.GetProperty("mode").GetString() == "EspecesCaisse");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync($"/api/reglements/{especes.GetProperty("id").GetGuid()}/annuler", new { motif = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PostAsJsonAsync($"/api/reglements/{especes.GetProperty("id").GetGuid()}/annuler", new { motif = "Erreur de saisie" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync($"/api/reglements/{especes.GetProperty("id").GetGuid()}/annuler", new { motif = "Encore" })).StatusCode);

        suivi = await SuiviAsync(admin, achatId);
        demande = suivi.GetProperty("remboursement");
        Assert.Equal("PartiellementRemboursee", demande.GetProperty("statut").GetString());
        Assert.Equal(60m, demande.GetProperty("reste").GetDecimal());
        Assert.Equal(3, demande.GetProperty("versements").GetArrayLength());
        caisse = await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        Assert.DoesNotContain(caisse.GetProperty("depenses").EnumerateArray(), d => d.GetProperty("montant").GetDecimal() == 60m);

        var actions = suivi.GetProperty("historique").EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToList();
        Assert.Contains("Création", actions);
        Assert.Contains("Demande envoyée", actions);
        Assert.Contains("Approbation (auto-approuvée)", actions);
        Assert.Contains("Versement annulé", actions);

        // L'achat ne s'annule pas tant que de l'argent a été versé.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/annuler", new { motif = "Test" })).StatusCode);
    }

    [Fact]
    public async Task Une_demande_refusee_peut_etre_refaite_et_le_comptoir_ne_voit_que_les_siennes()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var autre = await ComptoirAsync(factory, admin);

        var achatId = await AcheterAsync(comptoir, "Proprietaire", "Carte");
        Assert.True((await SuiviAsync(comptoir, achatId)).GetProperty("peutDemander").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.PostAsJsonAsync($"/api/achats/{achatId}/remboursement", new { montant = 200m })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await comptoir.PostAsJsonAsync($"/api/achats/{achatId}/remboursement", new { montant = 50m, note = "Huile" })).StatusCode);

        var liste = await autre.GetFromJsonAsync<JsonElement>("/api/remboursements");
        Assert.DoesNotContain(liste.GetProperty("demandes").EnumerateArray(), d => d.GetProperty("achatId").GetGuid() == achatId);
        liste = await admin.GetFromJsonAsync<JsonElement>("/api/remboursements?statut=Soumise");
        var id = liste.GetProperty("demandes").EnumerateArray().Single(d => d.GetProperty("achatId").GetGuid() == achatId).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/refuser", new { motif = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/refuser", new { motif = "Pas de facture" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/remboursements/{id}/versements", Versement(10m, "Carte"))).StatusCode);

        var suivi = await SuiviAsync(comptoir, achatId);
        Assert.Equal("Refusee", suivi.GetProperty("remboursement").GetProperty("statut").GetString());
        Assert.True(suivi.GetProperty("peutDemander").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await comptoir.PostAsJsonAsync($"/api/achats/{achatId}/remboursement", new { })).StatusCode);
        suivi = await SuiviAsync(comptoir, achatId);
        Assert.Equal("Soumise", suivi.GetProperty("remboursement").GetProperty("statut").GetString());
        Assert.Equal(1, suivi.GetProperty("demandesRefusees").GetInt32());

        // Un achat payé par le garage n'a rien à rembourser.
        var achatGarage = await AcheterAsync(comptoir, "Garage", "EspecesHorsCaisse");
        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.PostAsJsonAsync($"/api/achats/{achatGarage}/remboursement", new { })).StatusCode);

        // Annuler l'achat clôt la demande encore ouverte.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/annuler", new { motif = "Doublon" })).StatusCode);
        suivi = await SuiviAsync(admin, achatId);
        Assert.Equal("Refusee", suivi.GetProperty("remboursement").GetProperty("statut").GetString());
        Assert.False(suivi.GetProperty("peutDemander").GetBoolean());
    }

    [Fact]
    public async Task Une_facture_a_payer_se_solde_en_plusieurs_paiements()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);

        var achatId = await AcheterAsync(comptoir, "Garage", "Virement", paye: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/achats/a-payer")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync($"/api/achats/{achatId}/paiements", Versement(10m, "Carte"))).StatusCode);

        var aPayer = await admin.GetFromJsonAsync<JsonElement>("/api/achats/a-payer");
        Assert.Equal(119m, aPayer.EnumerateArray().Single(f => f.GetProperty("achatId").GetGuid() == achatId).GetProperty("reste").GetDecimal());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/paiements", Versement(19m, "EspecesCaisse"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/paiements", Versement(101m, "Carte"))).StatusCode);
        Assert.Equal(100m, (await SuiviAsync(admin, achatId)).GetProperty("resteAPayer").GetDecimal());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/paiements", Versement(100m, "Carte"))).StatusCode);

        aPayer = await admin.GetFromJsonAsync<JsonElement>("/api/achats/a-payer");
        Assert.DoesNotContain(aPayer.EnumerateArray(), f => f.GetProperty("achatId").GetGuid() == achatId);
        Assert.True((await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{achatId}")).GetProperty("paye").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/paiements", Versement(1m, "Carte"))).StatusCode);

        // Annuler les deux paiements remet la facture « à payer » ; l'achat peut alors être annulé.
        var paiements = (await SuiviAsync(admin, achatId)).GetProperty("paiements").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/annuler", new { motif = "Test" })).StatusCode);
        foreach (var p in paiements)
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/reglements/{p}/annuler", new { motif = "Erreur" })).StatusCode);
        Assert.False((await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{achatId}")).GetProperty("paye").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{achatId}/annuler", new { motif = "Test" })).StatusCode);
    }

    [Fact]
    public async Task Le_tableau_de_bord_compte_les_remboursements_a_decider()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        await AcheterAsync(comptoir, "Proprietaire", "Carte", demander: true);

        var tableau = await admin.GetFromJsonAsync<JsonElement>("/api/admin/tableau-de-bord?periode=jour");
        Assert.True(tableau.GetProperty("aValider").GetProperty("remboursementsAValider").GetInt32() >= 1);
        Assert.True(tableau.GetProperty("aValider").GetProperty("achatsAValider").GetInt32() >= 1);
    }
}
