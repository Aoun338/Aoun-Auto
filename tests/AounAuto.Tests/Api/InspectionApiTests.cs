using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AounAuto.Domain.Atelier;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class InspectionApiTests(BaseDeTestFixture baseDeTest)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>En-tête JPEG minimal suivi d'octets quelconques : suffit à la vérification du format.</summary>
    private static byte[] Jpeg(int taille = 2000)
    {
        var octets = new byte[taille];
        Random.Shared.NextBytes(octets);
        octets[0] = 0xFF; octets[1] = 0xD8; octets[2] = 0xFF;
        return octets;
    }

    private sealed record Degat(ZoneVehicule Zone, TypeDegat Type, string? Note, double? X = null, double? Y = null, double? Z = null);
    private sealed record Photo(Guid Id, DateTimeOffset AjouteeLe);
    private sealed record InspectionLue(Guid PassageId, int? Kilometrage, NiveauCarburant? Carburant, List<Degat> Degats, List<Photo> Photos,
        string? ObjetsLaisses, string? Remarque, DateTimeOffset FaiteLe, string? FaitePar, bool Modifiable);
    private sealed record PassageLu(Guid Id, Guid VehiculeId, bool Inspectee);
    private sealed record PassageHistorique(Guid Id, DateTimeOffset RecueLe, string Travaux, EtapePassage Etape, InspectionLue? Inspection);
    private sealed record Historique(Guid Id, string Immatriculation, string? Modele, string Telephone, List<PassageHistorique> Passages);

    private async Task<(ApiFactory Factory, HttpClient Client, string Dossier)> DemarrerAsync()
    {
        var dossier = Path.Combine(Path.GetTempPath(), "aoun-photos-" + Guid.NewGuid().ToString("N"));
        var factory = new ApiFactory(baseDeTest) { DossierPhotos = dossier };
        return (factory, await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant), dossier);
    }

    private static async Task<Guid> CreerPassage(HttpClient client, string? telephone = null, string immatriculation = "200 TU 1234",
        string poste = "Lavage")
    {
        var reponse = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = telephone ?? ApiFactory.NumeroAuHasard(), nom = "Sami", immatriculation, modele = "Clio", travaux = "Lavage complet",
            poste, dureeMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> Enregistrer(HttpClient client, Guid passage, object corps) =>
        client.PutAsJsonAsync($"/api/gerant/passages/{passage}/inspection", corps, Json);

    private static async Task<HttpResponseMessage> EnvoyerPhoto(HttpClient client, Guid passage, byte[] octets, string type = "image/jpeg")
    {
        using var contenu = new MultipartFormDataContent();
        var fichier = new ByteArrayContent(octets);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(type);
        contenu.Add(fichier, "photo", "IMG_0001.jpg");
        return await client.PostAsync($"/api/gerant/passages/{passage}/inspection/photos", contenu);
    }

    private static async Task<InspectionLue> Lire(HttpClient client, Guid passage) =>
        (await client.GetFromJsonAsync<InspectionLue>($"/api/gerant/passages/{passage}/inspection", Json))!;

    private async Task MarquerPrete(Guid passage)
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Passages.Where(p => p.Id == passage).ExecuteUpdateAsync(p => p.SetProperty(x => x.Etape, EtapePassage.Prete));
    }

    [Fact]
    public async Task Get_sans_inspection_renvoie_204()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        var reponse = await client.GetAsync($"/api/gerant/passages/{passage}/inspection");

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
    }

    [Fact]
    public async Task Put_puis_get_renvoie_les_valeurs()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        var reponse = await Enregistrer(client, passage, new
        {
            kilometrage = 123456, carburant = NiveauCarburant.Quart, objetsLaisses = "  Lunettes de soleil  ", remarque = "Client pressé",
            degats = new[] { new Degat(ZoneVehicule.Avant, TypeDegat.Rayure, "pare-choc gauche"), new Degat(ZoneVehicule.Jantes, TypeDegat.Eclat, null) },
        });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        var lue = await Lire(client, passage);
        Assert.Equal(123456, lue.Kilometrage);
        Assert.Equal(NiveauCarburant.Quart, lue.Carburant);
        Assert.Equal("Lunettes de soleil", lue.ObjetsLaisses);
        Assert.Equal("Client pressé", lue.Remarque);
        Assert.Equal(2, lue.Degats.Count);
        Assert.Contains(lue.Degats, d => d is { Zone: ZoneVehicule.Avant, Type: TypeDegat.Rayure, Note: "pare-choc gauche" });
        Assert.Equal("Gérant test", lue.FaitePar);
        Assert.True(lue.Modifiable);
    }

    [Fact]
    public async Task Put_deux_fois_remplace_les_degats_et_garde_les_photos()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await Enregistrer(client, passage, new { degats = new[] { new Degat(ZoneVehicule.Toit, TypeDegat.Bosse, null) } });
        Assert.Equal(HttpStatusCode.Created, (await EnvoyerPhoto(client, passage, Jpeg())).StatusCode);

        await Enregistrer(client, passage, new { kilometrage = 10, degats = new[] { new Degat(ZoneVehicule.Arriere, TypeDegat.Fissure, null) } });

        var lue = await Lire(client, passage);
        Assert.Equal(ZoneVehicule.Arriere, Assert.Single(lue.Degats).Zone);
        Assert.Single(lue.Photos);
    }

    [Fact]
    public async Task Put_refuse_si_voiture_prete()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await Enregistrer(client, passage, new { kilometrage = 5 });
        await MarquerPrete(passage);

        var reponse = await Enregistrer(client, passage, new { kilometrage = 6 });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        var lue = await Lire(client, passage);
        Assert.Equal(5, lue.Kilometrage);
        Assert.False(lue.Modifiable);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2_000_001)]
    public async Task Put_refuse_kilometrage_hors_limites(int km)
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        Assert.Equal(HttpStatusCode.BadRequest, (await Enregistrer(client, passage, new { kilometrage = km })).StatusCode);
    }

    [Fact]
    public async Task Put_refuse_plus_de_30_degats()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        var degats = Enumerable.Range(0, 31).Select(_ => new Degat(ZoneVehicule.Avant, TypeDegat.Rayure, null)).ToArray();

        Assert.Equal(HttpStatusCode.BadRequest, (await Enregistrer(client, passage, new { degats })).StatusCode);
    }

    [Fact]
    public async Task Put_passage_inconnu_renvoie_404()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;

        Assert.Equal(HttpStatusCode.NotFound, (await Enregistrer(client, Guid.NewGuid(), new { kilometrage = 1 })).StatusCode);
    }

    [Fact]
    public async Task Liste_passages_indique_inspectee()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var avec = await CreerPassage(client);
        var sans = await CreerPassage(client);
        await Enregistrer(client, avec, new { kilometrage = 1 });

        var passages = (await client.GetFromJsonAsync<List<PassageLu>>("/api/gerant/passages", Json))!;

        Assert.True(passages.Single(p => p.Id == avec).Inspectee);
        Assert.False(passages.Single(p => p.Id == sans).Inspectee);
        Assert.NotEqual(Guid.Empty, passages.Single(p => p.Id == avec).VehiculeId);
    }

    [Fact]
    public async Task Historique_liste_les_passages_du_plus_recent_au_plus_ancien()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var telephone = ApiFactory.NumeroAuHasard();
        var premier = await CreerPassage(client, telephone, "300 TU 9999");
        await Enregistrer(client, premier, new { kilometrage = 1000 });
        await MarquerPrete(premier);
        var second = await CreerPassage(client, telephone, "300 TU 9999");
        var vehicule = (await client.GetFromJsonAsync<List<PassageLu>>("/api/gerant/passages", Json))!.Single(p => p.Id == second).VehiculeId;

        var historique = (await client.GetFromJsonAsync<Historique>($"/api/gerant/vehicules/{vehicule}/historique", Json))!;

        Assert.Equal("300 TU 9999", historique.Immatriculation);
        Assert.Equal([second, premier], historique.Passages.Select(p => p.Id));
        Assert.Null(historique.Passages[0].Inspection);
        Assert.Equal(1000, historique.Passages[1].Inspection!.Kilometrage);
    }

    [Fact]
    public async Task Historique_vehicule_inconnu_renvoie_404()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/gerant/vehicules/{Guid.NewGuid()}/historique")).StatusCode);
    }

    // Points à vérifier à l'arrivée

    private sealed record PointLu(int Id, string Section, string Libelle, string? Resultat, string? Note);

    private static async Task<List<PointLu>> Points(HttpClient client, Guid passage) =>
        (await client.GetFromJsonAsync<List<PointLu>>($"/api/gerant/passages/{passage}/inspection/points", Json))!;

    private static async Task<int> Restants(HttpClient client, Guid passage) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/gerant/passages")).EnumerateArray()
            .Single(p => p.GetProperty("id").GetGuid() == passage).GetProperty("pointsArriveeRestants").GetInt32();

    [Fact]
    public async Task Points_seulement_pour_le_detailing()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var lavage = await CreerPassage(client);
        var detailing = await CreerPassage(client, poste: "Detailing");

        Assert.Empty(await Points(client, lavage));
        var points = await Points(client, detailing);
        Assert.Equal(["Extérieur", "Intérieur", "Avec le client"], points.Select(p => p.Section).Distinct());
        Assert.Equal(12, points.Count);
        Assert.Equal((0, 12), (await Restants(client, lavage), await Restants(client, detailing)));
    }

    [Fact]
    public async Task Points_gardes_puis_montres_au_poste_et_figes_quand_la_voiture_est_prete()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client, poste: "Detailing");

        (await Enregistrer(client, passage, new { kilometrage = 10, points = new object[]
        {
            new { pointId = 102, resultat = "NonConforme", note = " Griffe aile droite " }, new { pointId = 107, resultat = "Conforme" },
        } })).EnsureSuccessStatusCode();
        // Un enregistrement sans « points » (ancienne version de l'appli ouverte) n'efface rien.
        (await Enregistrer(client, passage, new { kilometrage = 11 })).EnsureSuccessStatusCode();

        Assert.Equal(10, await Restants(client, passage));
        Assert.Equal("Griffe aile droite", (await Points(client, passage)).Single(p => p.Id == 102).Note);
        var fiche = await client.GetFromJsonAsync<JsonElement>($"/api/qualite/passages/{passage}");
        Assert.Equal("Rayures et bosses", Assert.Single(fiche.GetProperty("reception").GetProperty("defauts").EnumerateArray()).GetProperty("libelle").GetString());
        // Les points de l'arrivée ne se mélangent pas à ceux du contrôle avant remise.
        Assert.DoesNotContain(fiche.GetProperty("points").EnumerateArray(), p => p.GetProperty("id").GetInt32() is > 100 and < 1000);

        await MarquerPrete(passage);
        Assert.Equal([102, 107], (await Points(client, passage)).Select(p => p.Id));
        Assert.Equal(0, await Restants(client, passage));
    }

    [Fact]
    public async Task Point_hors_de_la_liste_400()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var lavage = await CreerPassage(client);

        // 102 est réservé au detailing, 1 est un point de la remise.
        foreach (var id in new[] { 102, 1 })
            Assert.Equal(HttpStatusCode.BadRequest, (await Enregistrer(client, lavage, new { points = new[] { new { pointId = id, resultat = "Conforme" } } })).StatusCode);
    }

    // Photos

    [Fact]
    public async Task Photo_ajoutee_puis_relue()
    {
        var (factory, client, dossier) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        var octets = Jpeg();

        var reponse = await EnvoyerPhoto(client, passage, octets);

        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var photo = Assert.Single((await Lire(client, passage)).Photos);
        var image = await client.GetAsync($"/api/gerant/inspections/photos/{photo.Id}");
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(octets, await image.Content.ReadAsByteArrayAsync());
        // Le nom envoyé par le téléphone n'est jamais utilisé sur le disque.
        Assert.DoesNotContain(Directory.GetFiles(dossier, "*", SearchOption.AllDirectories), f => f.EndsWith("IMG_0001.jpg"));
    }

    [Fact]
    public async Task Photo_refusee_si_pas_une_image()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        var reponse = await EnvoyerPhoto(client, passage, "<html>pas une image</html>"u8.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Photo_trop_lourde_refusee()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        var reponse = await EnvoyerPhoto(client, passage, Jpeg(2 * 1024 * 1024 + 1));

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Photo_refusee_au_dela_de_12()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        for (var i = 0; i < Inspection.MaxPhotos; i++)
            Assert.Equal(HttpStatusCode.Created, (await EnvoyerPhoto(client, passage, Jpeg())).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await EnvoyerPhoto(client, passage, Jpeg())).StatusCode);
        Assert.Equal(Inspection.MaxPhotos, (await Lire(client, passage)).Photos.Count);
    }

    [Fact]
    public async Task Photo_refusee_si_voiture_prete_sans_fichier_ecrit()
    {
        var (factory, client, dossier) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await MarquerPrete(passage);

        var reponse = await EnvoyerPhoto(client, passage, Jpeg());

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.False(Directory.Exists(dossier) && Directory.EnumerateFiles(dossier, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task Photo_supprimee()
    {
        var (factory, client, dossier) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await EnvoyerPhoto(client, passage, Jpeg());
        var photo = Assert.Single((await Lire(client, passage)).Photos);

        var reponse = await client.DeleteAsync($"/api/gerant/inspections/photos/{photo.Id}");

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        Assert.Empty((await Lire(client, passage)).Photos);
        Assert.Empty(Directory.EnumerateFiles(dossier, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Suppression_photo_refusee_si_voiture_prete()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await EnvoyerPhoto(client, passage, Jpeg());
        var photo = Assert.Single((await Lire(client, passage)).Photos);
        await MarquerPrete(passage);

        var reponse = await client.DeleteAsync($"/api/gerant/inspections/photos/{photo.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Single((await Lire(client, passage)).Photos);
    }

    [Fact]
    public async Task Photo_sans_connexion_refusee()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);
        await EnvoyerPhoto(client, passage, Jpeg());
        var photo = Assert.Single((await Lire(client, passage)).Photos);

        var anonyme = await factory.CreateClient().GetAsync($"/api/gerant/inspections/photos/{photo.Id}");

        Assert.Equal(HttpStatusCode.Unauthorized, anonyme.StatusCode);
    }

    [Fact]
    public async Task Degat_garde_son_point_3d_et_la_couleur_va_au_vehicule()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        var reponse = await Enregistrer(client, passage, new
        {
            couleur = "rouge",
            degats = new[] { new { zone = "CoteGauche", type = "Rayure", note = (string?)null, x = 0.91, y = 0.52, z = -0.3 } },
        });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        var degat = Assert.Single((await Lire(client, passage)).Degats);
        Assert.Equal((0.91, 0.52, -0.3), (degat.X!.Value, degat.Y!.Value, degat.Z!.Value));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal("rouge", await db.Passages.Where(p => p.Id == passage).Select(p => p.Vehicule.Couleur).SingleAsync());
    }

    [Fact]
    public async Task Couleur_inconnue_ou_point_absurde_400()
    {
        var (factory, client, _) = await DemarrerAsync();
        using var _f = factory;
        var passage = await CreerPassage(client);

        Assert.Equal(HttpStatusCode.BadRequest, (await Enregistrer(client, passage, new { couleur = "fuchsia" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enregistrer(client, passage, new
        {
            degats = new[] { new { zone = "Avant", type = "Bosse", x = 500.0, y = 0.0, z = 0.0 } },
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = ApiFactory.NumeroAuHasard(), immatriculation = "201 TU 1", travaux = "Lavage", poste = "Lavage", dureeMinutes = 30, couleur = "fuchsia",
        })).StatusCode);
    }
}
