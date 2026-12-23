using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Api.Achats;
using AounAuto.Domain.Achats;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Commandes fournisseurs préparées sous le seuil, validées, envoyées puis reçues. Fournisseurs et produits au nom unique (base partagée).</summary>
[Collection("Base")]
public class CommandesApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    public Task InitializeAsync() => ViderAsync();

    public Task DisposeAsync() => ViderAsync();

    /// <summary>Les produits bas d'autres tests ne doivent pas entrer dans les commandes comptées ici, ni l'inverse.</summary>
    private async Task ViderAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.LignesAchat.Where(l => l.LigneCommandeId != null).ExecuteUpdateAsync(x => x.SetProperty(l => l.LigneCommandeId, (Guid?)null));
        await db.CommandesFournisseur.ExecuteDeleteAsync();
        await db.Produits.ExecuteUpdateAsync(x => x.SetProperty(p => p.SeuilMinimum, (decimal?)null).SetProperty(p => p.CommandeEcarteeLe, (DateTimeOffset?)null));
    }

    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private readonly EnvoiFactice _envoi = new();

    private ApiFactory Factory(out FakeTimeProvider horloge)
    {
        horloge = new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(9));
        return new ApiFactory(baseDeTest, horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };
    }

    private static string Unique(string nom) => nom + " " + Guid.NewGuid().ToString("N")[..8];

    private static async Task<Guid> Id(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task Ok(Task<HttpResponseMessage> appel)
    {
        var reponse = await appel;
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> FournisseurAsync(HttpClient admin, string? telephone = "71 234 567") =>
        await Id(await admin.PostAsJsonAsync("/api/stock/fournisseurs", new { nom = Unique("Pièces Auto"), telephone }));

    private static async Task<Guid> ProduitAsync(HttpClient admin, Guid? fournisseurId, decimal? seuil = 2, decimal? quantiteCommande = null) =>
        await Id(await admin.PostAsJsonAsync("/api/stock/produits", new
        {
            nom = Unique("Filtre"), categorieId = 2, unite = "Piece", seuilMinimum = seuil, fournisseurId, quantiteCommande,
        }));

    private async Task<HttpResponseMessage> AcheterAsync(HttpClient client, Guid? fournisseurId, params object[] lignes)
    {
        var achat = new
        {
            fournisseurId, date = _jour.ToString("yyyy-MM-dd"), numeroFacture = Guid.NewGuid().ToString("N")[..10], categorieId = 2, lignes, timbre = 0m,
            payePar = "Garage", modePaiement = "Carte", paye = true,
        };
        return await client.PostAsync("/api/achats",
            new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } });
    }

    private static object Ligne(Guid? produitId, decimal quantite, Guid? ligneCommandeId = null, string? libelle = null) =>
        new { produitId, libelle, quantite, prixUnitaireHt = 10m, tauxTva = 19m, remise = 0m, ligneCommandeId };

    private static async Task<int> VerifierAsync(HttpClient client)
    {
        var reponse = await client.PostAsJsonAsync("/api/commandes/verifier", new { });
        reponse.EnsureSuccessStatusCode();
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ajoutes").GetInt32();
    }

    private static async Task<List<JsonElement>> ListeAsync(HttpClient client, bool terminees = false) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/commandes?terminees=" + (terminees ? "true" : "false"))).GetProperty("commandes").EnumerateArray().ToList();

    private static async Task<JsonElement> LireAsync(HttpClient client, Guid id) => await client.GetFromJsonAsync<JsonElement>($"/api/commandes/{id}");

    private static string Statut(JsonElement c) => c.GetProperty("statut").GetString()!;
    private static Guid IdDe(JsonElement e) => e.GetProperty("id").GetGuid();
    private static JsonElement Seule(JsonElement commande) => Assert.Single(commande.GetProperty("lignes").EnumerateArray());

    [Fact]
    public async Task Sous_le_seuil_une_seule_commande_est_preparee_par_fournisseur_et_l_admin_est_prevenu()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (a, b) = (await FournisseurAsync(admin), await FournisseurAsync(admin));
        var p1 = await ProduitAsync(admin, a);
        await ProduitAsync(admin, a, quantiteCommande: 6);
        await ProduitAsync(admin, b);
        await ProduitAsync(admin, a, seuil: null); // sans seuil : jamais proposé

        Assert.Equal(3, await VerifierAsync(admin));
        Assert.Equal(0, await VerifierAsync(admin)); // rien en double

        var commandes = await ListeAsync(admin);
        Assert.Equal(2, commandes.Count);
        var chezA = commandes.Single(c => c.GetProperty("fournisseurId").GetGuid() == a);
        Assert.Equal([4m, 6m], chezA.GetProperty("lignes").EnumerateArray().Select(l => l.GetProperty("quantite").GetDecimal()).Order());
        Assert.Equal(JsonValueKind.Null, chezA.GetProperty("creePar").ValueKind);
        Assert.Equal(JsonValueKind.Null, chezA.GetProperty("message").ValueKind); // rien à envoyer avant la validation
        Assert.Equal(2, _envoi.Modeles.Count(m => m.Modele == AlerteCommande.Modele));

        // Le stock remonte par un achat ordinaire : la ligne calculée par l'appli disparaît.
        await Id(await AcheterAsync(admin, a, Ligne(p1, 10)));
        await VerifierAsync(admin);
        chezA = (await ListeAsync(admin)).Single(c => c.GetProperty("fournisseurId").GetGuid() == a);
        Assert.Equal(6m, Seule(chezA).GetProperty("quantite").GetDecimal());
    }

    [Fact]
    public async Task De_la_validation_a_la_livraison_en_deux_fois()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var fournisseur = await FournisseurAsync(admin);
        var produit = await ProduitAsync(admin, fournisseur);
        await VerifierAsync(admin);
        var id = IdDe(Assert.Single(await ListeAsync(admin)));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/commandes/{id}/envoyee", new { })).StatusCode);
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{id}/valider", new { }));
        var c = await LireAsync(admin, id);
        Assert.StartsWith("https://wa.me/21671234567?text=Bonjour", c.GetProperty("lienWhatsApp").GetString());
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{id}/envoyee", new { livraisonPrevue = _jour.AddDays(2).ToString("yyyy-MM-dd") }));
        Assert.Equal(0, await VerifierAsync(admin)); // déjà commandé

        var ligne = IdDe(Seule(c));
        var premier = await Id(await AcheterAsync(admin, fournisseur, Ligne(produit, 1, ligne)));
        c = await LireAsync(admin, id);
        Assert.Equal("RecueEnPartie", Statut(c));
        Assert.Equal(3m, Seule(c).GetProperty("reste").GetDecimal());
        Assert.Equal(1m, Seule(c).GetProperty("stock").GetDecimal()); // le stock vient de l'achat, une seule fois

        await Id(await AcheterAsync(admin, fournisseur, Ligne(produit, 3, ligne)));
        c = await LireAsync(admin, id);
        Assert.Equal("Recue", Statut(c));
        Assert.Equal(2, c.GetProperty("achats").GetArrayLength());
        Assert.Contains(await ListeAsync(admin, terminees: true), x => IdDe(x) == id);

        // Un achat annulé : la commande attend de nouveau sa marchandise.
        await Ok(admin.PostAsJsonAsync($"/api/achats/{premier}/annuler", new { motif = "Erreur" }));
        c = await LireAsync(admin, id);
        Assert.Equal("RecueEnPartie", Statut(c));
        Assert.Equal(3m, Seule(c).GetProperty("quantiteRecue").GetDecimal());

        await Ok(admin.PostAsJsonAsync($"/api/commandes/{id}/clore", new { motif = "Rupture" }));
        Assert.Equal("Recue", Statut(await LireAsync(admin, id)));
        Assert.Equal(HttpStatusCode.BadRequest, (await AcheterAsync(admin, fournisseur, Ligne(produit, 1, ligne))).StatusCode);
    }

    [Fact]
    public async Task Une_livraison_ne_se_rattache_pas_a_un_autre_produit()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var fournisseur = await FournisseurAsync(admin);
        await ProduitAsync(admin, fournisseur);
        var autre = await ProduitAsync(admin, fournisseur, seuil: null);
        await VerifierAsync(admin);
        var c = Assert.Single(await ListeAsync(admin));
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/valider", new { }));
        Assert.Equal(HttpStatusCode.BadRequest, (await AcheterAsync(admin, fournisseur, Ligne(autre, 1, IdDe(Seule(c))))).StatusCode);
    }

    [Fact]
    public async Task Un_produit_retire_ou_annule_n_est_pas_repropose_avant_une_semaine()
    {
        await using var factory = Factory(out var horloge);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ProduitAsync(admin, await FournisseurAsync(admin));
        await VerifierAsync(admin);
        var c = Assert.Single(await ListeAsync(admin));
        await Ok(admin.DeleteAsync($"/api/commandes/{IdDe(c)}/lignes/{IdDe(Seule(c))}"));
        Assert.Empty(await ListeAsync(admin)); // dernière ligne retirée : la commande disparaît
        Assert.Equal(0, await VerifierAsync(admin));

        horloge.Advance(TimeSpan.FromDays(8));
        Assert.Equal(1, await VerifierAsync(admin));
        c = Assert.Single(await ListeAsync(admin));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/annuler", new { motif = " " })).StatusCode);
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/annuler", new { motif = "Trop cher" }));
        Assert.Equal(0, await VerifierAsync(admin));
    }

    [Fact]
    public async Task Sans_fournisseur_on_le_choisit_et_il_devient_l_habituel()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var produit = await ProduitAsync(admin, null);
        await VerifierAsync(admin);
        var c = Assert.Single(await ListeAsync(admin));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/valider", new { })).StatusCode);

        var fournisseur = await FournisseurAsync(admin);
        await Ok(admin.PutAsJsonAsync($"/api/commandes/{IdDe(c)}/lignes/{IdDe(Seule(c))}/fournisseur", new { fournisseurId = fournisseur }));
        c = Assert.Single(await ListeAsync(admin));
        Assert.Equal(fournisseur, c.GetProperty("fournisseurId").GetGuid());
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/valider", new { }));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(fournisseur, (await db.Produits.SingleAsync(p => p.Id == produit)).FournisseurId);
    }

    [Fact]
    public async Task Une_piece_libre_se_commande_et_se_recoit_hors_stock()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var fournisseur = await FournisseurAsync(admin, telephone: null);
        var id = await Id(await admin.PostAsJsonAsync("/api/commandes/lignes", new { libelle = "Plaquettes Golf 7", quantite = 1m, fournisseurId = fournisseur }));
        Assert.Empty(_envoi.Modeles); // préparée par l'admin : pas d'alerte à lui-même
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{id}/valider", new { }));
        var c = await LireAsync(admin, id);
        Assert.Equal(JsonValueKind.Null, c.GetProperty("lienWhatsApp").ValueKind);
        Assert.Contains("Plaquettes Golf 7", c.GetProperty("message").GetString());
        await Id(await AcheterAsync(admin, fournisseur, Ligne(null, 1, IdDe(Seule(c)), "Plaquettes Golf 7")));
        Assert.Equal("Recue", Statut(await LireAsync(admin, id)));
    }

    [Fact]
    public async Task Le_gerant_prepare_mais_ne_valide_pas_et_le_comptoir_n_a_pas_acces()
    {
        await using var factory = Factory(out _);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (telGerant, telComptoir) = (ApiFactory.NumeroAuHasard(), ApiFactory.NumeroAuHasard());
        await Id(await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = telGerant, nom = "Chef", role = "gerant" }));
        await ApiFactory.CreerComptoirAsync(admin, telComptoir);
        await ProduitAsync(admin, await FournisseurAsync(admin));

        var comptoir = await factory.ClientConnecteAsync(telComptoir);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/commandes")).StatusCode);

        var gerant = await factory.ClientConnecteAsync(telGerant);
        Assert.Equal(1, await VerifierAsync(gerant));
        var c = Assert.Single(await ListeAsync(gerant));
        await Ok(gerant.PutAsJsonAsync($"/api/commandes/{IdDe(c)}/lignes/{IdDe(Seule(c))}", new { quantite = 8m }));
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/valider", new { })).StatusCode);

        await VerifierAsync(admin); // la quantité choisie par le gérant reste
        Assert.Equal(8m, Seule(await LireAsync(admin, IdDe(c))).GetProperty("quantite").GetDecimal());
        var tableau = await admin.GetFromJsonAsync<JsonElement>("/api/admin/tableau-de-bord");
        Assert.Equal(1, tableau.GetProperty("aValider").GetProperty("commandesAValider").GetInt32());
        await Ok(admin.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/valider", new { }));
        await Ok(gerant.PostAsJsonAsync($"/api/commandes/{IdDe(c)}/envoyee", new { }));
    }
}
