using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

/// <summary>La vidange guidée, de la réception au contrôle par un autre technicien.</summary>
[Collection("Base")]
public class VidangeApiTests(BaseDeTestFixture baseDeTest)
{
    private static Task<JsonElement> LireAsync(HttpResponseMessage reponse) => reponse.Content.ReadFromJsonAsync<JsonElement>();
    private static async Task<string> ErreurAsync(HttpResponseMessage reponse) => (await LireAsync(reponse)).GetProperty("erreur").GetString()!;
    private static string Plaque() => $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}";

    private static async Task<HttpClient> CompteAsync(ApiFactory factory, HttpClient admin, string role, string nom)
    {
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom, role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(numero);
    }

    private static async Task<int> FicheAsync(HttpClient client, string modele, string moteur) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/vidanges/fiches")).EnumerateArray()
            .First(f => f.GetProperty("modele").GetString() == modele && f.GetProperty("moteur").GetString()!.StartsWith(moteur)).GetProperty("id").GetInt32();

    private static Task<HttpResponseMessage> RecevoirAsync(HttpClient admin, string plaque, object? vidange, int serviceId = 9) => admin.PostAsJsonAsync("/api/gerant/passages", new
    {
        telephone = $"9{Random.Shared.Next(1000000, 9999999)}", immatriculation = plaque, travaux = "Vidange", montantTtc = 40m, poste = "Mecanique", dureeMinutes = 45, serviceId, vidange,
    });

    private static async Task<Guid> PassageAsync(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await LireAsync(reponse)).GetProperty("id").GetGuid();
    }

    private static Task<JsonElement> TravailAsync(HttpClient client, Guid id) => client.GetFromJsonAsync<JsonElement>($"/api/poste/voitures/{id}/fiche");

    private static List<JsonElement> Etapes(JsonElement fiche) => fiche.GetProperty("etapes").EnumerateArray().ToList();

    private static async Task CocherAsync(HttpClient client, Guid passage)
    {
        foreach (var e in Etapes(await TravailAsync(client, passage)).Where(e => e.GetProperty("statut").GetString() == "AFaire"))
            (await client.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{e.GetProperty("id").GetGuid()}", new { statut = "Faite" })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Vidange_guidee_puis_controlee_par_un_autre_technicien()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var karim = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var walid = await CompteAsync(factory, admin, "mecanicien", "Walid");
        var lavagiste = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var dokker = await FicheAsync(admin, "Dokker", "1.5 dCi");
        var plaque = Plaque();
        Assert.Equal(HttpStatusCode.BadRequest, (await RecevoirAsync(admin, plaque, new { ficheId = 999999 })).StatusCode);
        var passage = await PassageAsync(await RecevoirAsync(admin, plaque, new { ficheId = dokker, filtreHabitacle = true }));

        (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = true, controleObligatoire = true })).EnsureSuccessStatusCode();
        try
        {
            (await karim.PostAsync($"/api/poste/voitures/{passage}/commencer", null)).EnsureSuccessStatusCode();
            var fiche = await TravailAsync(karim, passage);
            var textes = Etapes(fiche).Select(e => e.GetProperty("libelle").GetString()!).ToList();
            Assert.Contains(textes, t => t.Contains("5W-30 RN0720"));
            Assert.Contains(textes, t => t.Contains("4,5 L"));
            Assert.Contains(textes, t => t.Contains("MISFAT Z642"));
            Assert.Contains(textes, t => t.Contains("MISFAT HB284"));
            Assert.DoesNotContain(textes, t => t.Contains('{') || t.Contains("Couvercle") || t.Contains("Filtre à air"));
            Assert.False(fiche.GetProperty("vidange").GetProperty("ficheVerifiee").GetBoolean());

            // Les litres sont demandés, même toutes les étapes cochées ; une quantité étrange fait relire.
            await CocherAsync(karim, passage);
            Assert.Contains("litres", await ErreurAsync(await karim.PostAsync($"/api/poste/voitures/{passage}/terminer", null)));
            var pose = $"/api/poste/voitures/{passage}/vidange/pose";
            Assert.Equal(HttpStatusCode.BadRequest, (await karim.PutAsJsonAsync(pose, new { huile = "Total 5W-30", filtres = "Z642", kilometrage = 90000 })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await karim.PutAsJsonAsync(pose, new { litres = 1.5, huile = "Total 5W-30", filtres = "Z642", kilometrage = 90000 })).StatusCode);
            var notee = await LireAsync(await karim.PutAsJsonAsync(pose, new { litres = 4.4, huile = "Total 5W-30", filtres = "Z642", kilometrage = 90000 }));
            Assert.Contains("4,4 L", notee.GetProperty("compteRendu").GetProperty("pieces").GetString());
            Assert.Contains("filtre d'habitacle", notee.GetProperty("compteRendu").GetProperty("travauxFaits").GetString());
            Assert.Equal(HttpStatusCode.NoContent, (await karim.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await karim.PutAsJsonAsync(pose, new { litres = 4.6, huile = "x", filtres = "x", kilometrage = 90000 })).StatusCode);

            // Karim a fait le travail : il ne se contrôle pas lui-même. Le lavagiste n'a pas accès. Walid, oui.
            async Task<bool> AContrôlerAsync(HttpClient c) => (await c.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("voitures").EnumerateArray()
                .Single(v => v.GetProperty("id").GetGuid() == passage).GetProperty("aControlerParMoi").GetBoolean();
            Assert.False(await AContrôlerAsync(karim));
            Assert.True(await AContrôlerAsync(walid));
            var url = $"/api/qualite/passages/{passage}";
            Assert.Equal(HttpStatusCode.Forbidden, (await lavagiste.GetAsync(url)).StatusCode);
            Assert.Contains("autre technicien", await ErreurAsync(await karim.PostAsJsonAsync($"{url}/valider", new { })));
            Assert.Contains("autre technicien", await ErreurAsync(await karim.PutAsJsonAsync($"{url}/reponses", new { reponses = Array.Empty<object>() })));

            var controle = await walid.GetFromJsonAsync<JsonElement>(url);
            var points = controle.GetProperty("points").EnumerateArray().ToList();
            Assert.Contains("bouchon de carter", points[0].GetProperty("libelle").GetString());
            Assert.Equal(9, points.Count(p => p.GetProperty("vital").GetBoolean()));
            Assert.Equal(4.4m, controle.GetProperty("vidange").GetProperty("litresVerses").GetDecimal());
            object Reponses(string pourVital) => new { reponses = points.Select(p => new { pointId = p.GetProperty("id").GetInt32(), resultat = p.GetProperty("vital").GetBoolean() ? pourVital : "NonApplicable" }) };
            Assert.Equal(HttpStatusCode.BadRequest, (await walid.PutAsJsonAsync($"{url}/reponses", Reponses("NonApplicable"))).StatusCode);
            (await walid.PutAsJsonAsync($"{url}/reponses", Reponses("Conforme"))).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.OK, (await walid.PostAsJsonAsync($"{url}/valider", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete" })).StatusCode);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = false, controleObligatoire = false })).EnsureSuccessStatusCode();
        }

        // La voiture revient : son moteur est proposé, avec ou sans espaces dans la plaque.
        var connue = await admin.GetFromJsonAsync<JsonElement>($"/api/vidanges/voiture?immatriculation={plaque.Replace(" ", "").ToLowerInvariant()}");
        Assert.Equal(dokker, connue.GetProperty("ficheId").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.GetAsync("/api/vidanges/voiture?immatriculation=000TU0000")).StatusCode);
        var fiches = await admin.GetFromJsonAsync<JsonElement>("/api/admin/fiches-moteur");
        Assert.Contains(4.4m, fiches.GetProperty("fiches").EnumerateArray().Single(f => f.GetProperty("id").GetInt32() == dokker).GetProperty("litresVerses").EnumerateArray().Select(l => l.GetDecimal()));
    }

    [Fact]
    public async Task Un_technicien_controle_seulement_les_vidanges()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var karim = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var freins = await PassageAsync(await RecevoirAsync(admin, Plaque(), null, serviceId: 10));
        Assert.Equal(HttpStatusCode.Forbidden, (await karim.GetAsync($"/api/qualite/passages/{freins}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await karim.GetAsync("/api/qualite/voitures")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await karim.PutAsJsonAsync($"/api/poste/voitures/{freins}/vidange", new { moteurLibre = "x", carburant = "Diesel" })).StatusCode);
        // Les freins gardent leurs points : fuite, voyant, bouchons ; aucun point de vidange.
        var points = (await admin.GetFromJsonAsync<JsonElement>($"/api/qualite/passages/{freins}")).GetProperty("points").EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(27, points);
        Assert.DoesNotContain(60, points);
    }

    [Fact]
    public async Task Mauvais_moteur_corrige_en_cours_de_travail()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var karim = await CompteAsync(factory, admin, "mecanicien", "Karim");
        // La réception n'a pas su : moteur écrit à la main, donc sans valeur.
        var passage = await PassageAsync(await RecevoirAsync(admin, Plaque(), new { moteurLibre = "Renault Clio inconnue", carburant = "Essence" }));
        (await karim.PostAsync($"/api/poste/voitures/{passage}/commencer", null)).EnsureSuccessStatusCode();
        var premiere = Etapes(await TravailAsync(karim, passage))[0];
        (await karim.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{premiere.GetProperty("id").GetGuid()}", new { statut = "Faite" })).EnsureSuccessStatusCode();
        Assert.Contains(Etapes(await TravailAsync(karim, passage)), e => e.GetProperty("libelle").GetString()!.Contains("la quantité du carnet"));

        var clio = await FicheAsync(karim, "Clio V", "1.0 TCe");
        var fiche = await LireAsync(await karim.PutAsJsonAsync($"/api/poste/voitures/{passage}/vidange", new { ficheId = clio }));
        var etapes = Etapes(fiche);
        Assert.Equal("Faite", etapes[0].GetProperty("statut").GetString());
        Assert.Equal(etapes.Count, etapes.Select(e => e.GetProperty("libelle").GetString()).Distinct().Count());
        Assert.Contains(etapes, e => e.GetProperty("libelle").GetString()!.Contains("douille de 27 mm"));
        Assert.DoesNotContain(etapes, e => e.GetProperty("libelle").GetString()!.Contains("dévissé : cloche"));
        Assert.Contains("MISFAT L145", fiche.GetRawText());
    }

    [Fact]
    public async Task L_admin_ajoute_corrige_et_verifie_une_fiche()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var gerant = await CompteAsync(factory, admin, "gerant", "Sami");
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/admin/fiches-moteur")).StatusCode);
        object Saisie(decimal? litres) => new { marque = "Fiat", modele = "Doblo", moteur = $"1.3 Multijet {Guid.NewGuid():N}"[..20], carburant = "Diesel",
            valeurs = new { viscosite = "5W-30", norme = "9.55535-S1", litres, typeFiltre = "Cartouche" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/fiches-moteur", Saisie(40m))).StatusCode);
        var id = (await LireAsync(await admin.PostAsJsonAsync("/api/admin/fiches-moteur", Saisie(null)))).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/admin/fiches-moteur/{id}/verifier", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/fiches-moteur/{id}", Saisie(3.2m))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/admin/fiches-moteur/{id}/verifier", new { })).StatusCode);
        await using var db = baseDeTest.CreerContexte();
        var fiche = await db.FichesMoteur.AsNoTracking().SingleAsync(f => f.Id == id);
        Assert.True(fiche.Verifiee);
        Assert.Equal(3.2m, fiche.Valeurs.Litres);
        await db.FichesMoteur.Where(f => f.Id == id).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Les_fiches_de_depart_sont_toutes_a_verifier()
    {
        await using var db = baseDeTest.CreerContexte();
        var fiches = await db.FichesMoteur.AsNoTracking().Where(f => f.Sources != null).ToListAsync();
        Assert.True(fiches.Count >= 30);
        Assert.All(fiches, f => Assert.False(f.Verifiee));
        Assert.Equal(fiches.Count, fiches.Select(f => (f.Nom, f.CodeMoteur)).Distinct().Count());
        // Un moteur sans quantité sûre dit pourquoi.
        Assert.All(fiches.Where(f => f.Valeurs.Litres is null), f => Assert.NotNull(f.Valeurs.NoteLitres));
        Assert.False(await db.EtapesTravail.AnyAsync(e => e.ServiceId == 9 && e.Libelle.StartsWith("Moteur démarré")));
    }
}
