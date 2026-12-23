using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Devis : demande du mécanicien, chiffrage, validation du propriétaire, réponse du client avec son lien.</summary>
[Collection("Base")]
public class DevisApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly EnvoiFactice _envoi = new();
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.Zero));

    private ApiFactory Factory() => new(baseDeTest, _horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private static async Task<HttpClient> CompteAsync(ApiFactory factory, HttpClient admin, string role, string nom)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom, role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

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

    private static Task<Guid> VoitureAsync(HttpClient admin, string telephone, decimal? montant = null, string poste = "Mecanique") =>
        Creer(admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone, nom = "Sami", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            modele = "Clio", travaux = "Bruit au freinage", montantTtc = montant, poste, dureeMinutes = 60,
        }));

    private static async Task<Guid> Creer(Task<HttpResponseMessage> appel) => await Id(await appel);

    private static object Saisie(decimal? prix, bool soumettre = false) => new
    {
        diagnostic = "Plaquettes avant usées", soumettre,
        lignes = new[] { new { type = "Piece", libelle = "Plaquettes avant", quantite = 1m, prixUnitaire = prix } },
    };

    private static async Task<JsonElement> DevisAsync(HttpClient client, Guid id) => await client.GetFromJsonAsync<JsonElement>($"/api/devis/{id}");
    private static async Task<string> StatutAsync(HttpClient client, Guid id) => (await DevisAsync(client, id)).GetProperty("resume").GetProperty("statut").GetString()!;
    private static async Task<string> JetonAsync(HttpClient client, Guid id) => (await DevisAsync(client, id)).GetProperty("lien").GetString()!.Split('/')[^1];

    private async Task<decimal?> MontantAsync(Guid passageId)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.Passages.Where(p => p.Id == passageId).Select(p => p.MontantTtc).SingleAsync();
    }

    [Fact]
    public async Task Du_diagnostic_du_mecanicien_a_l_accord_du_client()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var mecanicien = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var gerant = await CompteAsync(factory, admin, "gerant", "Nader");
        var telephone = ApiFactory.NumeroAuHasard();
        var passage = await VoitureAsync(admin, telephone);
        var produit = await Id(await admin.PostAsJsonAsync("/api/stock/produits",
            new { nom = "Plaquettes " + Guid.NewGuid().ToString("N")[..6], categorieId = 1, unite = "Piece", prixVente = 120m }));

        // Le mécanicien voit les pièces, jamais un prix ni le client.
        var vue = await mecanicien.GetStringAsync($"/api/poste/voitures/{passage}/devis");
        Assert.DoesNotContain("prix", vue, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Sami", vue);
        var id = await Creer(mecanicien.PostAsJsonAsync($"/api/poste/voitures/{passage}/devis", new
        {
            diagnostic = "Plaquettes avant usées, disques bons", heures = 1.5m,
            pieces = new object[] { new { produitId = produit, quantite = 1m }, new { libelle = "Liquide de frein", quantite = 1m } },
        }));
        Assert.Equal(HttpStatusCode.Conflict, (await mecanicien.PostAsJsonAsync($"/api/poste/voitures/{passage}/devis", new { diagnostic = "Encore" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await mecanicien.GetAsync($"/api/devis/{id}")).StatusCode);

        // Le prix de vente du stock est repris ; le reste est à saisir. Sans prix, rien ne part.
        var lignes = (await DevisAsync(gerant, id)).GetProperty("lignes").EnumerateArray().ToList();
        Assert.Equal(120m, lignes[0].GetProperty("prixUnitaire").GetDecimal());
        Assert.Equal(JsonValueKind.Null, lignes[1].GetProperty("prixUnitaire").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { })).StatusCode);

        await Ok(gerant.PutAsJsonAsync($"/api/devis/{id}", new
        {
            diagnostic = "Plaquettes avant usées, disques bons", soumettre = true,
            lignes = new object[]
            {
                new { type = "Piece", produitId = produit, libelle = "Plaquettes avant", quantite = 1m, prixUnitaire = 120m },
                new { type = "Piece", libelle = "Liquide de frein", quantite = 1m, prixUnitaire = 15.5m },
                new { type = "MainOeuvre", libelle = "Main-d'œuvre", quantite = 1.5m, prixUnitaire = 40m },
            },
        }));
        Assert.Contains(_envoi.Modeles, m => m.Modele == "devis_a_valider" && m.Telephone == ApiFactory.TelephoneGerant && m.Parametres[2] == "195,500");
        // Le gérant ne valide pas les prix au départ ; rien n'est parti au client.
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsJsonAsync($"/api/devis/{id}/valider", new { })).StatusCode);
        Assert.DoesNotContain(_envoi.Modeles, m => m.Telephone == telephone);

        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { validiteJours = 5 }));
        var message = Assert.Single(_envoi.Modeles, m => m.Modele == "devis_a_accepter" && m.Telephone == telephone);
        Assert.Equal(["195,500", "15/03/2026"], [message.Parametres[2], message.Parametres[4]]);

        // Le client ouvre son lien sans compte : lire ne change rien ; un appui accepte, un deuxième ne casse rien.
        var client = factory.CreateClient();
        var url = "/api/devis-client/" + message.Parametres[3].Split('/')[^1];
        Assert.Equal("Envoye", (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("statut").GetString());
        Assert.Equal("Envoye", await StatutAsync(admin, id));
        await Ok(client.PostAsJsonAsync(url + "/reponse", new { accepte = true }));
        await Ok(client.PostAsJsonAsync(url + "/reponse", new { accepte = true }));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url + "/reponse", new { accepte = false })).StatusCode);

        Assert.Equal("Accepte", await StatutAsync(admin, id));
        Assert.Equal(195.5m, await MontantAsync(passage));
        Assert.Single(_envoi.Modeles, m => m.Modele == "devis_reponse");
        var poste = await mecanicien.GetFromJsonAsync<JsonElement>("/api/poste");
        Assert.Equal("Accepte", poste.GetProperty("voitures").EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == passage).GetProperty("devis").GetString());
    }

    [Fact]
    public async Task Reprendre_un_devis_coupe_l_ancien_lien()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var passage = await VoitureAsync(admin, ApiFactory.NumeroAuHasard());
        var id = await Creer(admin.PostAsJsonAsync($"/api/devis/voitures/{passage}", Saisie(100m)));
        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { }));
        var ancien = await JetonAsync(admin, id);

        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/reprendre", new { }));
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/devis-client/{ancien}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/devis-client/{ancien}/reponse", new { accepte = true })).StatusCode);

        await Ok(admin.PutAsJsonAsync($"/api/devis/{id}", Saisie(80m)));
        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { }));
        await Ok(client.PostAsJsonAsync($"/api/devis-client/{await JetonAsync(admin, id)}/reponse", new { accepte = false, motif = "Trop cher" }));
        Assert.Equal("Trop cher", (await DevisAsync(admin, id)).GetProperty("motif").GetString());
        Assert.Null(await MontantAsync(passage));
    }

    [Fact]
    public async Task Le_montant_suit_les_devis_acceptes_sans_remplacer_un_montant_saisi()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await CompteAsync(factory, admin, "employe", "Mouna");

        async Task<Guid> AccepterAsync(Guid passage, decimal prix)
        {
            var id = await Creer(admin.PostAsJsonAsync($"/api/devis/voitures/{passage}", Saisie(prix)));
            await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { }));
            await Ok(comptoir.PostAsJsonAsync($"/api/devis/{id}/reponse", new { accepte = true }));
            return id;
        }

        var voiture = await VoitureAsync(admin, ApiFactory.NumeroAuHasard());
        await AccepterAsync(voiture, 100m);
        var second = await AccepterAsync(voiture, 40m);
        Assert.Equal(140m, await MontantAsync(voiture));
        Assert.Equal("Mouna", (await DevisAsync(admin, second)).GetProperty("reponseNoteePar").GetString());

        // Un devis accepté ne s'annule que par celui qui valide.
        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.PostAsJsonAsync($"/api/devis/{second}/annuler", new { motif = "Erreur" })).StatusCode);
        await Ok(admin.PostAsJsonAsync($"/api/devis/{second}/annuler", new { motif = "Le client a changé d'avis" }));
        Assert.Equal(100m, await MontantAsync(voiture));

        var dejaChiffree = await VoitureAsync(admin, ApiFactory.NumeroAuHasard(), montant: 55m);
        await AccepterAsync(dejaChiffree, 100m);
        Assert.Equal(55m, await MontantAsync(dejaChiffree));
    }

    [Fact]
    public async Task Un_devis_expire_ou_une_voiture_prete_ne_s_accepte_plus()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var telephone = ApiFactory.NumeroAuHasard();
        var passage = await VoitureAsync(admin, telephone);
        var id = await Creer(admin.PostAsJsonAsync($"/api/devis/voitures/{passage}", Saisie(100m)));
        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/valider", new { validiteJours = 1 }));
        var client = factory.CreateClient();
        var url = $"/api/devis-client/{await JetonAsync(admin, id)}";
        var espace = await factory.ClientConnecteAsync(telephone);
        async Task<int> AccueilAsync() => (await espace.GetFromJsonAsync<JsonElement>("/api/client/accueil")).GetProperty("devis").GetArrayLength();
        Assert.Equal(1, await AccueilAsync());

        _horloge.Advance(TimeSpan.FromDays(2));
        Assert.True((await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("expire").GetBoolean());
        Assert.Equal(0, await AccueilAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url + "/reponse", new { accepte = true })).StatusCode);

        // Renvoyé : même lien, de nouveau valable.
        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/renvoyer", new { validiteJours = 3 }));
        Assert.False((await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("expire").GetBoolean());

        await Ok(admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 100m }));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url + "/reponse", new { accepte = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/devis/voitures/{passage}", Saisie(10m))).StatusCode);
    }

    [Fact]
    public async Task Tarifs_reserves_a_l_admin_et_devis_a_revoir()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await CompteAsync(factory, admin, "gerant", "Nader");
        var tarifs = new { tauxMainOeuvreHoraire = 42m, margePieces = 25m };
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PutAsJsonAsync("/api/devis/tarifs", tarifs)).StatusCode);
        var avant = await admin.GetFromJsonAsync<JsonElement>("/api/devis/tarifs");
        try
        {
            Assert.Equal(JsonValueKind.Null, (await gerant.GetFromJsonAsync<JsonElement>("/api/devis/aide")).GetProperty("heureMainOeuvre").ValueKind);
            await Ok(admin.PutAsJsonAsync("/api/devis/tarifs", tarifs));
            Assert.Equal(42m, (await gerant.GetFromJsonAsync<JsonElement>("/api/devis/aide")).GetProperty("heureMainOeuvre").GetDecimal());
        }
        finally
        {
            await using var db = baseDeTest.CreerContexte();
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.TarifsDevisConfirmesLe, (DateTimeOffset?)null)
                .SetProperty(x => x.TauxMainOeuvreHoraire, avant.GetProperty("tauxMainOeuvreHoraire").GetDecimal())
                .SetProperty(x => x.MargePieces, avant.GetProperty("margePieces").GetDecimal()));
        }

        var passage = await VoitureAsync(admin, ApiFactory.NumeroAuHasard());
        var id = await Creer(gerant.PostAsJsonAsync($"/api/devis/voitures/{passage}", Saisie(100m, soumettre: true)));
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsJsonAsync($"/api/devis/{id}/a-revoir", new { motif = "x" })).StatusCode);
        await Ok(admin.PostAsJsonAsync($"/api/devis/{id}/a-revoir", new { motif = "Vérifie le prix des plaquettes" }));
        Assert.Equal("Vérifie le prix des plaquettes", (await DevisAsync(gerant, id)).GetProperty("resume").GetProperty("aRevoir").GetString());
        await Ok(gerant.PostAsJsonAsync($"/api/devis/{id}/annuler", new { motif = "Fin du test" }));
    }
}
