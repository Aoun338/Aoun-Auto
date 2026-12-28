using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>
/// Chaque test se place sur un jour passé que personne d'autre n'utilise, à 14:00 heure de Tunis.
/// Les produits et fournisseurs ont un nom unique : la base est partagée avec les autres tests.
/// </summary>
[Collection("Base")]
public class AchatsApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private string Jour => _jour.ToString("yyyy-MM-dd");

    private ApiFactory Factory() => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(13)))
    {
        Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()),
    };

    private static string Unique(string nom) => nom + " " + Guid.NewGuid().ToString("N")[..8];

    // Un JPEG minimal différent à chaque appel (l'empreinte doit changer).
    private static byte[] Photo() => [0xFF, 0xD8, 0xFF, 0xE0, .. Guid.NewGuid().ToByteArray()];

    private static async Task<Guid> Id(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> ProduitAsync(HttpClient client, string nom, string unite = "Litre", int categorieId = 1) =>
        await Id(await client.PostAsJsonAsync("/api/stock/produits", new { nom, categorieId, unite, seuilMinimum = 2 }));

    private static async Task<Guid> FournisseurAsync(HttpClient client) =>
        await Id(await client.PostAsJsonAsync("/api/achats/fournisseurs", new { nom = Unique("Fournisseur") }));

    private static Task<HttpResponseMessage> AcheterAsync(HttpClient client, object achat, params (byte[] Contenu, string Nom)[] fichiers)
    {
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        foreach (var (contenu, nom) in fichiers)
        {
            var f = new ByteArrayContent(contenu);
            f.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            formulaire.Add(f, "fichiers", nom);
        }
        return client.PostAsync("/api/achats", formulaire);
    }

    private object Achat(Guid? fournisseurId, string? numero, object[] lignes, string payePar = "Garage", string mode = "EspecesHorsCaisse",
        bool paye = true, Guid? employeId = null, bool confirmerDoublon = false) => new
    {
        fournisseurId, date = Jour, numeroFacture = numero, categorieId = 1, lignes, timbre = 1m, payePar, employeId, modePaiement = mode, paye,
        confirmerDoublon,
    };

    private static object Ligne(Guid? produitId, decimal quantite, decimal prix, decimal tva = 19, string? libelle = null) =>
        new { produitId, libelle = libelle ?? (produitId is null ? "Divers" : null), quantite, prixUnitaireHt = prix, tauxTva = tva, remise = 0m };

    private static async Task<JsonElement> ProduitStock(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/stock/produits/{id}")).GetProperty("produit");

    private static async Task<HttpClient> ComptoirAsync(ApiFactory factory, HttpClient admin)
    {
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        return await factory.ClientConnecteAsync(numero);
    }

    [Fact]
    public async Task Le_comptoir_enregistre_un_achat_avec_sa_facture_et_le_stock_monte()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var huile = await ProduitAsync(admin, Unique("Huile 10W-40"));
        var fournisseur = await FournisseurAsync(comptoir);

        var id = await Id(await AcheterAsync(comptoir, Achat(fournisseur, Unique("FA"), [Ligne(huile, 5, 10m), Ligne(null, 1, 3m, 0, "Chiffons")]),
            (Photo(), "facture.jpg")));

        var detail = await comptoir.GetFromJsonAsync<JsonElement>($"/api/achats/{id}");
        Assert.Equal("AValider", detail.GetProperty("statut").GetString());
        Assert.Equal(53.000m, detail.GetProperty("totalHt").GetDecimal());
        Assert.Equal(63.500m, detail.GetProperty("totalTtc").GetDecimal()); // 50 + 9,5 TVA + 3 + 1 timbre
        Assert.Equal(1, detail.GetProperty("justificatifs").GetArrayLength());
        Assert.False(detail.GetProperty("peutValider").GetBoolean());

        var stock = await ProduitStock(admin, huile);
        Assert.Equal(5m, stock.GetProperty("quantite").GetDecimal());
        Assert.Equal(11.900m, stock.GetProperty("coutMoyen").GetDecimal()); // 59,5 TTC / 5 L

        // Le justificatif se relit ; le comptoir ne peut pas valider, l'admin oui.
        var justificatif = detail.GetProperty("justificatifs")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync($"/api/achats/justificatifs/{justificatif}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsync($"/api/achats/{id}/valider", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/achats/{id}/valider", null)).StatusCode);
        Assert.Equal("Valide", (await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{id}")).GetProperty("statut").GetString());
    }

    [Fact]
    public async Task La_meme_facture_ou_le_meme_fichier_ne_s_enregistre_pas_deux_fois()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var fournisseur = await FournisseurAsync(admin);
        var numero = Unique("FA");
        var photo = Photo();
        var premier = await Id(await AcheterAsync(admin, Achat(fournisseur, numero, [Ligne(null, 1, 10m)]), (photo, "a.jpg")));

        var memeNumero = await AcheterAsync(admin, Achat(fournisseur, " " + numero.ToLowerInvariant() + " ", [Ligne(null, 1, 20m)]));
        Assert.Equal(HttpStatusCode.Conflict, memeNumero.StatusCode);
        Assert.Equal(premier, (await memeNumero.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("achatId").GetGuid());

        var memeFichier = await AcheterAsync(admin, Achat(fournisseur, Unique("FA"), [Ligne(null, 1, 20m)]), (photo, "copie.jpg"));
        Assert.Equal(HttpStatusCode.Conflict, memeFichier.StatusCode);

        // Ticket sans numéro, même jour, même montant : confirmation demandée, puis accepté.
        Assert.Equal(HttpStatusCode.Created, (await AcheterAsync(admin, Achat(fournisseur, null, [Ligne(null, 1, 7m)]))).StatusCode);
        var semblable = await AcheterAsync(admin, Achat(fournisseur, null, [Ligne(null, 1, 7m)]));
        Assert.Equal(HttpStatusCode.Conflict, semblable.StatusCode);
        Assert.Equal("doublon", (await semblable.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("confirmation").GetString());
        Assert.Equal(HttpStatusCode.Created, (await AcheterAsync(admin, Achat(fournisseur, null, [Ligne(null, 1, 7m)], confirmerDoublon: true))).StatusCode);
    }

    [Fact]
    public async Task Un_fichier_qui_n_est_ni_photo_ni_pdf_est_refuse_et_un_pdf_accepte()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var texte = await AcheterAsync(admin, Achat(null, Unique("FA"), [Ligne(null, 1, 10m)]), ("bonjour"u8.ToArray(), "facture.pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, texte.StatusCode);

        byte[] pdf = [.. "%PDF-1.4\n"u8.ToArray(), .. Guid.NewGuid().ToByteArray()];
        var id = await Id(await AcheterAsync(admin, Achat(null, Unique("FA"), [Ligne(null, 1, 10m)]), (pdf, "facture.pdf")));
        var piece = (await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{id}")).GetProperty("justificatifs")[0];
        Assert.Equal("application/pdf", piece.GetProperty("typeContenu").GetString());
    }

    [Fact]
    public async Task Paye_avec_la_caisse_l_achat_devient_une_depense_du_jour_et_l_annulation_la_retire()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var filtre = await ProduitAsync(admin, Unique("Filtre à huile"), "Piece", 2);
        var id = await Id(await AcheterAsync(comptoir, Achat(null, Unique("T"), [Ligne(filtre, 4, 10m, 0)], mode: "EspecesCaisse")));

        var caisse = await comptoir.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        var depense = caisse.GetProperty("depenses").EnumerateArray().Single(d => d.GetProperty("achatId").ValueKind == JsonValueKind.String
            && d.GetProperty("achatId").GetGuid() == id);
        Assert.Equal(41m, depense.GetProperty("montant").GetDecimal()); // 40 + 1 de timbre
        Assert.Equal("Mecanique", depense.GetProperty("colonne").GetString());

        // Elle ne se modifie pas depuis la caisse.
        var depenseId = depense.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.DeleteAsync($"/api/caisse/depenses/{depenseId}")).StatusCode);

        // Annulation par l'admin : motif obligatoire, stock repris, dépense retirée, achat toujours visible.
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync($"/api/achats/{id}/annuler", new { motif = "Erreur" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/achats/{id}/annuler", new { motif = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{id}/annuler", new { motif = "Saisi deux fois" })).StatusCode);

        Assert.Equal(0m, (await ProduitStock(admin, filtre)).GetProperty("quantite").GetDecimal());
        var fiche = await admin.GetFromJsonAsync<JsonElement>($"/api/stock/produits/{filtre}");
        Assert.Equal(["AnnulationAchat", "Achat"], fiche.GetProperty("mouvements").EnumerateArray().Select(m => m.GetProperty("type").GetString()!).ToArray());
        caisse = await comptoir.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}");
        Assert.DoesNotContain(caisse.GetProperty("depenses").EnumerateArray(), d => d.GetProperty("id").GetGuid() == depenseId);
        Assert.Equal("Annule", (await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{id}")).GetProperty("statut").GetString());
    }

    [Fact]
    public async Task Une_annulation_refusee_garde_la_depense_de_la_caisse()
    {
        var vente = new StockQuiChange(baseDeTest);
        using var factory = new ApiFactory(baseDeTest,
            new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(13)))
        {
            Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice())
                .ConfigureDbContext<AounAutoDbContext>(o => o.AddInterceptors(vente)),
        };
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var filtre = await ProduitAsync(admin, Unique("Filtre"), "Piece", 2);
        var id = await Id(await AcheterAsync(admin, Achat(null, Unique("T"), [Ligne(filtre, 4, 10m, 0)], mode: "EspecesCaisse")));
        async Task<int> DepensesAsync() => (await admin.GetFromJsonAsync<JsonElement>($"/api/caisse/{Jour}")).GetProperty("depenses").EnumerateArray()
            .Count(d => d.GetProperty("achatId").ValueKind == JsonValueKind.String && d.GetProperty("achatId").GetGuid() == id);

        // Le stock du produit change pendant l'annulation : elle est refusée, et rien ne doit avoir bougé.
        vente.Produit = filtre;
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/achats/{id}/annuler", new { motif = "Erreur" })).StatusCode);
        Assert.Equal(1, await DepensesAsync());
        Assert.NotEqual("Annule", (await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{id}")).GetProperty("statut").GetString());

        // Deuxième essai, sans concurrence : tout part ensemble.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/achats/{id}/annuler", new { motif = "Erreur" })).StatusCode);
        Assert.Equal(0, await DepensesAsync());
    }

    /// <summary>Sort une unité du produit, par une autre connexion, juste avant le prochain enregistrement.</summary>
    private sealed class StockQuiChange(BaseDeTestFixture baseDeTest) : SaveChangesInterceptor
    {
        public Guid? Produit { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> resultat,
            CancellationToken ct = default)
        {
            if (Produit is { } id)
            {
                Produit = null;
                await using var db = baseDeTest.CreerContexte();
                await db.Produits.Where(p => p.Id == id).ExecuteUpdateAsync(p => p.SetProperty(x => x.Quantite, x => x.Quantite - 1), ct);
            }
            return resultat;
        }
    }

    [Fact]
    public async Task Paye_de_sa_poche_l_achat_ne_touche_pas_la_caisse()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var refuse = await AcheterAsync(admin, Achat(null, Unique("T"), [Ligne(null, 1, 10m)], payePar: "Proprietaire", mode: "EspecesCaisse"));
        Assert.Equal(HttpStatusCode.BadRequest, refuse.StatusCode);

        var id = await Id(await AcheterAsync(admin, Achat(null, Unique("T"), [Ligne(null, 1, 10m)], payePar: "Proprietaire", mode: "Carte")));
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/achats/{id}");
        Assert.Equal("Proprietaire", detail.GetProperty("payePar").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("depenseId").ValueKind);
        Assert.Equal("Valide", detail.GetProperty("statut").GetString()); // saisi par l'admin
    }

    [Fact]
    public async Task Le_comptoir_ne_voit_que_ses_achats_et_pas_les_couts_du_stock()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var achatAdmin = await Id(await AcheterAsync(admin, Achat(null, Unique("T"), [Ligne(null, 1, 10m)])));
        var achatComptoir = await Id(await AcheterAsync(comptoir, Achat(null, Unique("T"), [Ligne(null, 1, 10m)])));

        var liste = (await comptoir.GetFromJsonAsync<JsonElement>($"/api/achats?du={Jour}&au={Jour}")).EnumerateArray().Select(a => a.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(achatComptoir, liste);
        Assert.DoesNotContain(achatAdmin, liste);
        Assert.Equal(HttpStatusCode.NotFound, (await comptoir.GetAsync($"/api/achats/{achatAdmin}")).StatusCode);

        var stock = await comptoir.GetFromJsonAsync<JsonElement>("/api/stock");
        Assert.False(stock.GetProperty("voitLesCouts").GetBoolean());
        Assert.Equal(0m, stock.GetProperty("valeurTotale").GetDecimal());

        // Le comptoir ne crée pas de fiche produit et ne corrige pas le stock.
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync("/api/stock/produits", new { nom = "X", categorieId = 1, unite = "Piece" })).StatusCode);
    }

    [Fact]
    public async Task L_admin_regle_les_acces_achats_et_stock_de_chaque_profil()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);

        var modules = (await comptoir.GetFromJsonAsync<string[]>("/api/moi/modules"))!;
        Assert.Contains("achats", modules);
        Assert.Contains("stock", modules);
        Assert.DoesNotContain("achats-valider", modules);

        var droits = await admin.GetFromJsonAsync<JsonElement>("/api/admin/droits");
        var achats = droits.GetProperty("modules").EnumerateArray().Where(m => m.GetProperty("groupe").GetString() == "Achats et stock")
            .Select(m => m.GetProperty("cle").GetString()).ToList();
        Assert.Equal(["stock", "achats", "achats-tous", "produits-fournisseurs", "achats-valider", "stock-corriger", "remboursements-approuver",
            "fournisseurs-payer", "stock-sortir"], achats);
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/droits/employe/achats", new { autorise = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/achats/references")).StatusCode);
            Assert.DoesNotContain("achats", (await comptoir.GetFromJsonAsync<string[]>("/api/moi/modules"))!);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/droits/employe/achats", new { autorise = true })).EnsureSuccessStatusCode();
        }
        Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync("/api/achats/references")).StatusCode);
    }

    [Fact]
    public async Task Une_correction_de_stock_cree_un_mouvement_avec_motif()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var shampoing = await ProduitAsync(admin, Unique("Shampoing"), "Litre", 4);
        await Id(await AcheterAsync(admin, Achat(null, Unique("T"), [Ligne(shampoing, 10, 8m, 0)])));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/stock/produits/{shampoing}/correction",
            new { quantiteComptee = 7.5m, motif = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/stock/produits/{shampoing}/correction",
            new { quantiteComptee = 7.5m, motif = "Comptage du soir" })).StatusCode);

        var fiche = await admin.GetFromJsonAsync<JsonElement>($"/api/stock/produits/{shampoing}");
        Assert.Equal(7.5m, fiche.GetProperty("produit").GetProperty("quantite").GetDecimal());
        var correction = fiche.GetProperty("mouvements")[0];
        Assert.Equal("Correction", correction.GetProperty("type").GetString());
        Assert.Equal(-2.5m, correction.GetProperty("quantite").GetDecimal());
        Assert.Equal("Comptage du soir", correction.GetProperty("motif").GetString());
    }
}
