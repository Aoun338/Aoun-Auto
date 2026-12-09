using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Caisse;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class CorrectionsApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private string Jour => _jour.ToString("yyyy-MM-dd");
    private string Hier => _jour.AddDays(-1).ToString("yyyy-MM-dd");

    private ApiFactory Factory(IEnvoiWhatsApp? envoi = null) =>
        new(baseDeTest, new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(new TimeOnly(13, 0)), TimeSpan.Zero)))
        {
            Remplacements = s => s.AddSingleton(envoi ?? new EnvoiFactice()),
        };

    private static async Task<(HttpClient Admin, HttpClient Comptoir)> ClientsAsync(ApiFactory factory)
    {
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero, "Amine");
        return (admin, await factory.ClientConnecteAsync(numero));
    }

    private static async Task<Guid> IdDe(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> VoiturePayeeAsync(HttpClient client, decimal montant = 30m)
    {
        var id = await IdDe(await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = ApiFactory.NumeroAuHasard(), immatriculation = "300 TU 3", travaux = "Lavage", montantTtc = montant, poste = "Lavage", dureeMinutes = 30,
        }));
        (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).EnsureSuccessStatusCode();
        return id;
    }

    private Task<HttpResponseMessage> DemanderAjout(HttpClient client, string jour, decimal montant = 15m) =>
        client.PostAsJsonAsync("/api/caisse/demandes", new
        {
            jour, type = "AjoutDepense", libelle = "Oubli produits", montant, colonne = "Lavage", motif = "Oublié hier soir",
        });

    private async Task<decimal> DepensesDu(HttpClient client, string jour) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/caisse/{jour}")).GetProperty("resume").GetProperty("totalDepenses").GetDecimal();

    [Fact]
    public async Task Admin_corrige_montant_et_poste_d_une_voiture_payee()
    {
        using var factory = Factory();
        var (admin, _) = await ClientsAsync(factory);
        var id = await VoiturePayeeAsync(admin, 30m);

        var reponse = await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/correction", new { montantTtc = 120m, poste = "Mecanique" });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        var caisse = await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        Assert.Equal(120m, caisse.GetProperty("resume").GetProperty("mecanique").GetProperty("recettes").GetDecimal());
        Assert.Equal(0m, caisse.GetProperty("resume").GetProperty("lavageDetailing").GetProperty("recettes").GetDecimal());
    }

    [Fact]
    public async Task Comptoir_ne_peut_pas_corriger_une_voiture_payee_directement()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var id = await VoiturePayeeAsync(admin);

        var reponse = await comptoir.PutAsJsonAsync($"/api/gerant/passages/{id}/correction", new { montantTtc = 120m, poste = "Mecanique" });

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
    }

    [Fact]
    public async Task Demande_ajout_depense_acceptee_s_applique()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var id = await IdDe(await DemanderAjout(comptoir, Hier));

        var reponse = await admin.PostAsync($"/api/gerant/demandes/{id}/accepter", null);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(15m, await DepensesDu(admin, Hier));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(StatutDemande.Acceptee, (await db.DemandesCorrection.SingleAsync(d => d.Id == id)).Statut);
    }

    [Fact]
    public async Task Demande_refusee_ne_change_rien()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var id = await IdDe(await DemanderAjout(comptoir, Hier));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/gerant/demandes/{id}/refuser", null)).StatusCode);

        Assert.Equal(0m, await DepensesDu(admin, Hier));
        var mes = await comptoir.GetFromJsonAsync<JsonElement>("/api/caisse/demandes");
        Assert.Equal("Refusee", mes.EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == id).GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Demande_suppression_acceptee_supprime()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var depense = await IdDe(await admin.PostAsJsonAsync($"/api/caisse/{Hier}/depenses", new { libelle = "Doublon", montant = 9m, colonne = "Commun" }));
        var id = await IdDe(await comptoir.PostAsJsonAsync("/api/caisse/demandes",
            new { jour = Hier, type = "SuppressionDepense", depenseId = depense, motif = "Saisie en double" }));

        (await admin.PostAsync($"/api/gerant/demandes/{id}/accepter", null)).EnsureSuccessStatusCode();

        Assert.Equal(0m, await DepensesDu(admin, Hier));
    }

    [Fact]
    public async Task Demande_correction_passage_acceptee()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var passage = await VoiturePayeeAsync(admin, 30m);
        var id = await IdDe(await comptoir.PostAsJsonAsync("/api/caisse/demandes",
            new { jour = Jour, type = "CorrectionPassage", passageId = passage, montantTtc = 35m, poste = "Lavage", motif = "Option oubliée" }));

        (await admin.PostAsync($"/api/gerant/demandes/{id}/accepter", null)).EnsureSuccessStatusCode();

        var caisse = await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        Assert.Equal(35m, caisse.GetProperty("resume").GetProperty("totalRecettes").GetDecimal());
    }

    [Fact]
    public async Task Accepter_deux_fois_applique_une_fois()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var id = await IdDe(await DemanderAjout(comptoir, Hier, 15m));

        var reponses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => admin.PostAsync($"/api/gerant/demandes/{id}/accepter", null)));

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(15m, await DepensesDu(admin, Hier));
    }

    [Fact]
    public async Task Demande_sur_depense_supprimee_409_reste_en_attente()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var depense = await IdDe(await admin.PostAsJsonAsync($"/api/caisse/{Hier}/depenses", new { libelle = "Eau", montant = 20m, colonne = "Commun" }));
        var id = await IdDe(await comptoir.PostAsJsonAsync("/api/caisse/demandes",
            new { jour = Hier, type = "ModificationDepense", depenseId = depense, libelle = "Eau", montant = 25m, colonne = "Commun", motif = "Mauvais montant" }));
        await admin.DeleteAsync($"/api/caisse/depenses/{depense}");

        var reponse = await admin.PostAsync($"/api/gerant/demandes/{id}/accepter", null);

        Assert.Equal(HttpStatusCode.Conflict, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(StatutDemande.EnAttente, (await db.DemandesCorrection.SingleAsync(d => d.Id == id)).Statut);
    }

    [Fact]
    public async Task Demande_previent_l_admin_sur_whatsapp()
    {
        var envoi = new EnvoiFactice();
        using var factory = Factory(envoi);
        var (_, comptoir) = await ClientsAsync(factory);

        await IdDe(await DemanderAjout(comptoir, Hier));

        var alerte = Assert.Single(envoi.Modeles, m => m.Modele == "demande_correction_caisse");
        Assert.Equal(ApiFactory.TelephoneGerant, alerte.Telephone);
        Assert.Equal("Amine", alerte.Parametres[0]);
    }

    [Fact]
    public async Task Echec_whatsapp_demande_quand_meme_creee()
    {
        using var factory = Factory(new EnvoiEnPanne());
        var (admin, comptoir) = await ClientsAsync(factory);

        var id = await IdDe(await DemanderAjout(comptoir, Hier));

        var attente = await admin.GetFromJsonAsync<JsonElement>("/api/caisse/demandes?statut=EnAttente");
        Assert.Contains(attente.EnumerateArray(), d => d.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task Comptoir_voit_seulement_ses_demandes()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var autreNumero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, autreNumero);
        var autre = await factory.ClientConnecteAsync(autreNumero);
        var mienne = await IdDe(await DemanderAjout(comptoir, Hier));
        var sienne = await IdDe(await DemanderAjout(autre, Hier));

        var vues = (await comptoir.GetFromJsonAsync<JsonElement>("/api/caisse/demandes")).EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ToList();

        Assert.Contains(mienne, vues);
        Assert.DoesNotContain(sienne, vues);
    }

    [Fact]
    public async Task Comptoir_voit_le_statut_de_ses_demandes_dans_la_caisse()
    {
        using var factory = Factory();
        var (admin, comptoir) = await ClientsAsync(factory);
        var autreNumero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, autreNumero);
        var autre = await IdDe(await DemanderAjout(await factory.ClientConnecteAsync(autreNumero), Hier));
        var id = await IdDe(await DemanderAjout(comptoir, Hier));
        await admin.PostAsync($"/api/gerant/demandes/{id}/refuser", null);

        var caisse = await comptoir.GetFromJsonAsync<JsonElement>($"/api/caisse/{Hier}");

        var demandes = caisse.GetProperty("demandes").EnumerateArray().ToList();
        Assert.Equal("Refusee", demandes.Single(d => d.GetProperty("id").GetGuid() == id).GetProperty("statut").GetString());
        Assert.DoesNotContain(demandes, d => d.GetProperty("id").GetGuid() == autre);
        var vueAdmin = await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Hier}");
        Assert.Contains(vueAdmin.GetProperty("demandes").EnumerateArray(), d => d.GetProperty("id").GetGuid() == autre);
    }

    [Fact]
    public async Task Code_demande_avant_desactivation_ne_connecte_plus()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        var compte = await ApiFactory.CreerComptoirAsync(admin, numero);
        var client = factory.CreateClient();
        var code = await (await client.PostAsJsonAsync("/api/auth/code", new { telephone = numero })).Content.ReadFromJsonAsync<ApiFactory.ReponseCode>();
        await admin.PutAsJsonAsync($"/api/gerant/comptes/{compte}/actif", new { actif = false });

        var connexion = await client.PostAsJsonAsync("/api/auth/connexion", new { telephone = numero, code = code!.CodeSimulation });

        Assert.Equal(HttpStatusCode.Unauthorized, connexion.StatusCode);
    }

    [Fact]
    public async Task Demande_sans_motif_400()
    {
        using var factory = Factory();
        var (_, comptoir) = await ClientsAsync(factory);

        var reponse = await comptoir.PostAsJsonAsync("/api/caisse/demandes",
            new { jour = Hier, type = "AjoutDepense", libelle = "x", montant = 5m, colonne = "Lavage", motif = "" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    private sealed class EnvoiEnPanne : IEnvoiWhatsApp
    {
        public Task<string?> EnvoyerTexteAsync(string t, string texte, CancellationToken ct) => throw new ErreurWhatsApp("panne");
        public Task<string?> EnvoyerModeleAsync(string t, string m, string l, IReadOnlyList<string> p, CancellationToken ct) => throw new ErreurWhatsApp("panne");
        public Task<string?> EnvoyerModeleAvecBoutonsAsync(string t, string m, string l, IReadOnlyList<string> p, IReadOnlyList<string> c, CancellationToken ct) =>
            throw new ErreurWhatsApp("panne");
        public Task<string?> EnvoyerCodeConnexionAsync(string t, string m, string l, string code, CancellationToken ct) => throw new ErreurWhatsApp("panne");
    }
}
