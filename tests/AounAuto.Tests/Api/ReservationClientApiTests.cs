using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AounAuto.Tests.Api.ApiFactory;

namespace AounAuto.Tests.Api;

/// <summary>Réservation en 3 étapes dans l'appli : prestations, créneaux réels, demande soumise au gérant.</summary>
[Collection("Base")]
public class ReservationClientApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly EnvoiFactice _envoi = new();

    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.RendezVous.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => InitializeAsync();

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    /// <summary>Un jour ouvré assez loin pour passer le délai minimum (pas un dimanche, jour de fermeture).</summary>
    private static DateOnly JourOuvre()
    {
        var jour = HeureTunisie.Jour(DateTimeOffset.UtcNow).AddDays(3);
        return jour.DayOfWeek == DayOfWeek.Sunday ? jour.AddDays(1) : jour;
    }

    private static DateOnly ProchainDimanche()
    {
        var jour = HeureTunisie.Jour(DateTimeOffset.UtcNow).AddDays(2);
        while (jour.DayOfWeek != DayOfWeek.Sunday)
            jour = jour.AddDays(1);
        return jour;
    }

    private static DateTimeOffset A(DateOnly jour, int heure) => HeureTunisie.Le(jour, new TimeOnly(heure, 0));

    private static async Task<HttpResponseMessage> Reserver(HttpClient client, int serviceId, DateTimeOffset debut, object? vehicule = null) =>
        await client.PostAsJsonAsync("/api/client/reservations",
            vehicule ?? new { serviceId, debut, modeleVehiculeId = 2 });

    [Fact]
    public async Task Prestations_listees_avec_formules_et_prix_a_confirmer()
    {
        var reponse = await Factory().CreateClient().GetFromJsonAsync<JsonElement>("/api/prestations?categorieId=3");

        var prestations = reponse.GetProperty("prestations").EnumerateArray().ToList();
        Assert.Equal(11, prestations.Count);
        var polissage = prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.Polissage);
        Assert.True(polissage.GetProperty("reservable").GetBoolean());
        var formules = polissage.GetProperty("formules").EnumerateArray().ToList();
        Assert.Equal(2, formules.Count);
        Assert.All(formules, f => Assert.Equal("AConfirmer", f.GetProperty("statutPrix").GetString()));
        Assert.All(formules, f => Assert.Equal(JsonValueKind.Null, f.GetProperty("prixTtc").ValueKind));
        // Ajoutée sans prix ni durée : visible mais pas encore réservable.
        var vapeur = prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.NettoyageVapeur);
        Assert.False(vapeur.GetProperty("reservable").GetBoolean());
        Assert.Empty(vapeur.GetProperty("formules").EnumerateArray());
        // Prestation ajoutée le 19/12/2026 : son service est masqué tant que l'admin ne l'a pas activé.
        var phares = prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.RenovationPhares);
        Assert.Equal("Rénovation des phares", phares.GetProperty("nom").GetString());
        Assert.False(phares.GetProperty("reservable").GetBoolean());
        // Vitres teintées (26/12/2026) : sans prix ni durée, donc pas réservable, mais ses étapes se lisent déjà.
        var vitres = prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.VitresTeintees);
        Assert.False(vitres.GetProperty("reservable").GetBoolean());
        Assert.InRange(vitres.GetProperty("etapes").GetArrayLength(), 5, 7);
        // Chaque formule a son propre déroulé : la correction n'existe que dans le polissage complet.
        static bool Corrige(JsonElement f) => f.GetProperty("etapes").EnumerateArray().Any(e => e.GetProperty("titre").GetString() == "Correction");
        Assert.True(Corrige(formules.Single(f => f.GetProperty("serviceId").GetInt32() == 7)));
        Assert.False(Corrige(formules.Single(f => f.GetProperty("serviceId").GetInt32() == 6)));
        Assert.Equal("Lavage Premium", prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.LavageComplet).GetProperty("nom").GetString());
        // « Autres travaux » reste sur devis quelle que soit la taille.
        var autres = prestations.Single(p => p.GetProperty("cle").GetString() == Prestations.MecaniqueRapide)
            .GetProperty("formules").EnumerateArray().Single(f => f.GetProperty("serviceId").GetInt32() == 11);
        Assert.Equal("SurDevis", autres.GetProperty("statutPrix").GetString());
        // Options : seulement celles que le client choisit (pas le supplément en pourcentage).
        Assert.DoesNotContain(reponse.GetProperty("options").EnumerateArray(), o => o.GetProperty("nom").GetString()!.StartsWith("Supplément"));
    }

    [Fact]
    public async Task Prix_vient_de_la_grille_de_la_categorie()
    {
        await using var db = baseDeTest.CreerContexte();
        var tarif = TarifService.Prix(1, 3, 27.500m);
        db.Tarifs.Add(tarif);
        await db.SaveChangesAsync();
        try
        {
            var client = Factory().CreateClient();
            var berline = await client.GetFromJsonAsync<JsonElement>("/api/prestations?categorieId=3");
            var compacte = await client.GetFromJsonAsync<JsonElement>("/api/prestations?categorieId=2");

            static JsonElement Lavage(JsonElement r) => r.GetProperty("prestations").EnumerateArray()
                .Single(p => p.GetProperty("cle").GetString() == Prestations.LavageExterieur).GetProperty("formules")[0];
            Assert.Equal(("Prix", 27.500m), (Lavage(berline).GetProperty("statutPrix").GetString(), Lavage(berline).GetProperty("prixTtc").GetDecimal()));
            Assert.Equal("AConfirmer", Lavage(compacte).GetProperty("statutPrix").GetString());
        }
        finally
        {
            await db.Tarifs.Where(t => t.Id == tarif.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Creneaux_montrent_libres_et_pris()
    {
        using var factory = Factory();
        var jour = JourOuvre();
        var premier = await factory.ClientConnecteAsync(NumeroAuHasard());
        Assert.Equal(HttpStatusCode.Created, (await Reserver(premier, 1, A(jour, 10))).StatusCode);
        var second = await factory.ClientConnecteAsync(NumeroAuHasard());

        var reponse = await second.GetFromJsonAsync<JsonElement>($"/api/client/creneaux?serviceId=1&jour={jour:yyyy-MM-dd}");

        Assert.Equal(30, reponse.GetProperty("dureeMinutes").GetInt32());
        var creneaux = reponse.GetProperty("creneaux").EnumerateArray().ToList();
        // 8 h à 18 h par pas de 30 min, le dernier départ à 17 h 30 pour 30 min.
        Assert.Equal(20, creneaux.Count);
        var pris = creneaux.Single(c => c.GetProperty("debut").GetDateTimeOffset() == A(jour, 10));
        Assert.False(pris.GetProperty("libre").GetBoolean());
        Assert.True(creneaux.Single(c => c.GetProperty("debut").GetDateTimeOffset() == A(jour, 11)).GetProperty("libre").GetBoolean());
    }

    [Fact]
    public async Task Jour_ferme_sans_creneau_et_marque_dans_le_calendrier()
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());
        var dimanche = ProchainDimanche();

        var creneaux = await client.GetFromJsonAsync<JsonElement>($"/api/client/creneaux?serviceId=1&jour={dimanche:yyyy-MM-dd}");
        var calendrier = await client.GetFromJsonAsync<JsonElement>("/api/client/disponibilites?serviceId=1");

        Assert.Empty(creneaux.GetProperty("creneaux").EnumerateArray());
        var jours = calendrier.GetProperty("jours").EnumerateArray().ToList();
        Assert.Equal(CalculCreneaux.JoursMaximum + 1, jours.Count);
        var ferme = jours.Single(j => j.GetProperty("jour").GetString() == dimanche.ToString("yyyy-MM-dd"));
        Assert.True(ferme.GetProperty("ferme").GetBoolean());
        Assert.Equal(0, ferme.GetProperty("libres").GetInt32());
        Assert.Contains(jours, j => j.GetProperty("libres").GetInt32() > 0);
    }

    [Fact]
    public async Task Reservation_cree_une_demande_a_valider_et_alerte_le_gerant()
    {
        using var factory = Factory();
        var tel = NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(tel);
        var debut = A(JourOuvre(), 9);

        var reponse = await client.PostAsJsonAsync("/api/client/reservations",
            new { serviceId = 2, debut, modeleVehiculeId = 2, options = new[] { 1 }, prixTtc = 1m });

        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EnAttente", corps.GetProperty("statut").GetString());
        Assert.Equal("BMW Série 3", corps.GetProperty("vehicule").GetString());
        Assert.Equal("Berline", corps.GetProperty("categorie").GetString());
        // Le prix envoyé par le client est ignoré : seule la grille compte (vide ici).
        Assert.Equal("AConfirmer", corps.GetProperty("statutPrix").GetString());
        Assert.Equal(JsonValueKind.Null, corps.GetProperty("prixTtc").ValueKind);

        await using var db = baseDeTest.CreerContexte();
        var demande = await db.RendezVous.AsNoTracking().Include(r => r.Client).SingleAsync(r => r.Id == corps.GetProperty("id").GetGuid());
        Assert.Equal((OrigineRdv.Application, StatutRdv.EnAttente, tel, 3), (demande.Origine, demande.Statut, demande.Client.Telephone, demande.CategorieVehiculeId));
        Assert.Equal("Désodorisation", demande.Options);
        Assert.Equal(debut.ToUniversalTime(), demande.Debut);
        var alerte = Assert.Single(_envoi.Boutons, b => b.Telephone == TelephoneGerant);
        Assert.Contains("BMW Série 3 (appli)", alerte.Parametres[1]);

        var mesDemandes = await client.GetFromJsonAsync<JsonElement>("/api/client/reservations");
        Assert.Single(mesDemandes.EnumerateArray());
    }

    [Fact]
    public async Task Complements_annee_immatriculation_numero_et_commentaire_gardes_et_vus_du_gerant()
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());
        var debut = A(JourOuvre(), 9);

        var reponse = await client.PostAsJsonAsync("/api/client/reservations", new
        {
            serviceId = 1, debut, modeleVehiculeId = 2, annee = 2021, immatriculation = " 123  tu 4567 ",
            telephoneContact = "98 765 432", commentaire = "  Petite rayure sur la portière arrière.  ",
        });

        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((2021, "123 TU 4567", "+21698765432", "Petite rayure sur la portière arrière."),
            (corps.GetProperty("annee").GetInt32(), corps.GetProperty("immatriculation").GetString(),
                corps.GetProperty("telephoneContact").GetString(), corps.GetProperty("commentaire").GetString()));

        var gerant = await factory.ClientConnecteAsync(TelephoneGerant);
        var liste = await gerant.GetFromJsonAsync<JsonElement>("/api/gerant/rdv");
        var rdv = liste.EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == corps.GetProperty("id").GetGuid());
        Assert.Equal(("Application", "BMW Série 3", 2021, "Berline", "Petite rayure sur la portière arrière."),
            (rdv.GetProperty("origine").GetString(), rdv.GetProperty("vehicule").GetString(), rdv.GetProperty("annee").GetInt32(),
                rdv.GetProperty("categorie").GetString(), rdv.GetProperty("commentaire").GetString()));
    }

    [Theory]
    [InlineData(1949, null, null, "Année")]
    [InlineData(null, "12345", null, "téléphone")]
    [InlineData(null, null, 501, "Commentaire")]
    public async Task Complements_invalides_refuses(int? annee, string? telephone, int? longueurCommentaire, string mot)
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        var reponse = await client.PostAsJsonAsync("/api/client/reservations", new
        {
            serviceId = 1, debut = A(JourOuvre(), 10), modeleVehiculeId = 2, annee, telephoneContact = telephone,
            commentaire = longueurCommentaire is { } n ? new string('a', n) : null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Contains(mot, (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("erreur").GetString());
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.RendezVous.AnyAsync());
    }

    [Fact]
    public async Task Creneau_deja_pris_refuse_en_conflit()
    {
        using var factory = Factory();
        var debut = A(JourOuvre(), 14);
        var premier = await factory.ClientConnecteAsync(NumeroAuHasard());
        var second = await factory.ClientConnecteAsync(NumeroAuHasard());

        Assert.Equal(HttpStatusCode.Created, (await Reserver(premier, 1, debut)).StatusCode);
        var reponse = await Reserver(second, 1, debut);

        Assert.Equal(HttpStatusCode.Conflict, reponse.StatusCode);
        Assert.Contains("pris", (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("erreur").GetString());
    }

    [Fact]
    public async Task Prestation_pas_encore_reservable_refusee()
    {
        using var factory = Factory();
        await using var db = baseDeTest.CreerContexte();
        var vapeur = await db.Services.AsNoTracking().SingleAsync(s => s.PrestationCle == Prestations.NettoyageVapeur);
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        var reponse = await Reserver(client, vapeur.Id, A(JourOuvre(), 10));

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.False(await db.RendezVous.AnyAsync());
    }

    [Fact]
    public async Task Autre_vehicule_reconnu_ou_categorie_choisie()
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());
        var jour = JourOuvre();

        var reconnu = await (await Reserver(client, 1, A(jour, 8), new { serviceId = 1, debut = A(jour, 8), vehicule = "vw golf 8 gti" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var choisi = await (await Reserver(client, 1, A(jour, 15), new { serviceId = 1, debut = A(jour, 15), vehicule = "Kia Sportage", categorieVehiculeId = 4 }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var sansVehicule = await Reserver(client, 1, A(jour, 16), new { serviceId = 1, debut = A(jour, 16) });

        Assert.Equal("Compacte", reconnu.GetProperty("categorie").GetString());
        Assert.Equal(("Kia Sportage", "SUV"), (choisi.GetProperty("vehicule").GetString(), choisi.GetProperty("categorie").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, sansVehicule.StatusCode);
    }

    [Fact]
    public async Task Le_gabarit_vient_du_modele_choisi()
    {
        using var factory = Factory();
        var client = factory.CreateClient();
        var modeles = (await client.GetFromJsonAsync<JsonElement>("/api/tarifs/modeles")).EnumerateArray().ToList();
        Assert.True(modeles.Count > 100);
        // Chaque gabarit a des modèles, du petit citadin à l'utilitaire.
        Assert.Equal(6, modeles.Select(m => m.GetProperty("categorieVehiculeId").GetInt32()).Distinct().Count());

        var moi = await factory.ClientConnecteAsync(NumeroAuHasard());
        foreach (var (modele, gabarit) in new[] { ("Peugeot 3008", "SUV"), ("Kia Picanto", "Petite citadine"), ("Renault Master", "Utilitaire"), ("Toyota Hilux", "Grand SUV / 4x4") })
        {
            var cree = await moi.PostAsJsonAsync("/api/client/vehicules", new { immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}", modele });
            Assert.Equal(HttpStatusCode.Created, cree.StatusCode);
            Assert.Equal(gabarit, (await cree.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("categorie").GetString());
        }
    }

    [Fact]
    public async Task Vehicules_du_client_seulement()
    {
        using var factory = Factory();
        var moi = await factory.ClientConnecteAsync(NumeroAuHasard());
        var autre = await factory.ClientConnecteAsync(NumeroAuHasard());

        var cree = await moi.PostAsJsonAsync("/api/client/vehicules", new { immatriculation = " 123 tu 4567 ", modele = "Mercedes Classe C 200" });
        Assert.Equal(HttpStatusCode.Created, cree.StatusCode);
        var vehicule = await cree.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("123 TU 4567", "Berline"), (vehicule.GetProperty("immatriculation").GetString(), vehicule.GetProperty("categorie").GetString()));
        Assert.Equal(HttpStatusCode.Conflict,
            (await moi.PostAsJsonAsync("/api/client/vehicules", new { immatriculation = "123 TU 4567" })).StatusCode);

        Assert.Single((await moi.GetFromJsonAsync<JsonElement>("/api/client/vehicules")).EnumerateArray());
        Assert.Empty((await autre.GetFromJsonAsync<JsonElement>("/api/client/vehicules")).EnumerateArray());
        var vole = await Reserver(autre, 1, A(JourOuvre(), 12), new { serviceId = 1, debut = A(JourOuvre(), 12), vehiculeId = vehicule.GetProperty("id").GetGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, vole.StatusCode);

        var reservation = await Reserver(moi, 1, A(JourOuvre(), 12), new { serviceId = 1, debut = A(JourOuvre(), 12), vehiculeId = vehicule.GetProperty("id").GetGuid() });
        Assert.Equal(HttpStatusCode.Created, reservation.StatusCode);
    }

    [Fact]
    public async Task Routes_client_fermees_sans_connexion()
    {
        var anonyme = Factory().CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonyme.GetAsync("/api/client/creneaux?serviceId=1&jour=2027-01-04")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonyme.PostAsJsonAsync("/api/client/reservations", new { serviceId = 1 })).StatusCode);
    }
}
