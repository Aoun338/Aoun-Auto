using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Offres;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AounAuto.Tests.Api.ApiFactory;

namespace AounAuto.Tests.Api;

/// <summary>
/// Les offres sont communes à toute la base de test : chaque test met les offres existantes en pause,
/// crée les siennes, puis remet tout en place (les tests de la collection « Base » ne tournent pas en parallèle).
/// </summary>
[Collection("Base")]
public class AvantagesAtelierApiTests(BaseDeTestFixture baseDeTest)
{
    public static Offre Carte(int? max = null) => new()
    {
        Nom = "Carte test", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.CumulPassages, PosteDeclencheur = TypePoste.Lavage,
        NombrePassages = 5, Cadeau = TypeCadeau.PassageOffert, PosteCadeau = TypePoste.Lavage, MaxClients = max,
    };

    public static Offre PremierDetailing() => new()
    {
        Nom = "Premier detailing test", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.PremierPassage,
        PosteDeclencheur = TypePoste.Detailing, Cadeau = TypeCadeau.Remise, PosteCadeau = TypePoste.Detailing, Pourcentage = 20m,
    };

    public static Offre ApresDetailing() => new()
    {
        Nom = "Après detailing test", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.ApresPassage,
        PosteDeclencheur = TypePoste.Detailing, Cadeau = TypeCadeau.PassageOffert, PosteCadeau = TypePoste.Lavage, Quantite = 3,
    };

    public static Offre Campagne() => new()
    {
        Nom = "Aïd test", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.Campagne, Cadeau = TypeCadeau.Remise, Pourcentage = 15m,
        DebutLe = DateTimeOffset.UtcNow.AddDays(-1), FinLe = DateTimeOffset.UtcNow.AddDays(10),
    };

    /// <summary>Seules ces offres sont actives jusqu'à Dispose.</summary>
    public sealed class OffresIsolees : IAsyncDisposable
    {
        private readonly BaseDeTestFixture _base;
        private readonly Dictionary<int, EtatOffre> _etats;
        public List<Offre> Offres { get; }

        private OffresIsolees(BaseDeTestFixture b, Dictionary<int, EtatOffre> etats, List<Offre> offres) =>
            (_base, _etats, Offres) = (b, etats, offres);

        public static async Task<OffresIsolees> CreerAsync(BaseDeTestFixture b, params Offre[] offres)
        {
            await using var db = b.CreerContexte();
            var etats = await db.Offres.ToDictionaryAsync(o => o.Id, o => o.Etat);
            await db.Offres.ExecuteUpdateAsync(o => o.SetProperty(x => x.Etat, EtatOffre.EnPause));
            db.Offres.AddRange(offres);
            await db.SaveChangesAsync();
            return new OffresIsolees(b, etats, offres.ToList());
        }

        public async ValueTask DisposeAsync()
        {
            await using var db = _base.CreerContexte();
            var ids = Offres.Select(o => o.Id).ToList();
            await db.Offres.Where(o => ids.Contains(o.Id)).ExecuteUpdateAsync(o => o.SetProperty(x => x.Etat, EtatOffre.Terminee));
            foreach (var (id, etat) in _etats)
                await db.Offres.Where(o => o.Id == id).ExecuteUpdateAsync(o => o.SetProperty(x => x.Etat, etat));
        }
    }

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };

    /// <summary>Crée une voiture pour ce client et l'amène à l'étape voulue.</summary>
    internal static async Task<Guid> VoitureAsync(HttpClient admin, string telephone, TypePoste poste, decimal montant, string etape = "Payee")
    {
        var creation = await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone, nom = "Ali", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            travaux = "Travaux", montantTtc = montant, poste = poste.ToString(), dureeMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await AvancerAsync(admin, id, etape);
        return id;
    }

    internal static async Task AvancerAsync(HttpClient admin, Guid id, string etape)
    {
        if (etape is "Prete" or "Payee")
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).StatusCode);
        if (etape == "Payee")
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).StatusCode);
    }

    private static async Task<List<JsonElement>> Avantages(HttpClient admin, Guid passage) =>
        (await admin.GetFromJsonAsync<List<JsonElement>>($"/api/gerant/passages/{passage}/avantages"))!;

    private static Task<HttpResponseMessage> Utiliser(HttpClient admin, Guid passage, string reference) =>
        admin.PostAsJsonAsync($"/api/gerant/passages/{passage}/avantage", new { reference });

    private async Task<decimal?> Montant(Guid passage)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.Passages.Where(p => p.Id == passage).Select(p => p.MontantTtc).SingleAsync();
    }

    private async Task<int> BonsDisponibles(string telephone, int offreId)
    {
        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == telephone);
        return await db.Bons.CountAsync(b => b.ClientId == client.Id && b.OffreId == offreId && b.UtiliseLe == null);
    }

    [Fact]
    public async Task Cinquieme_lavage_paye_donne_un_lavage_offert()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        for (var i = 0; i < 4; i++)
            await VoitureAsync(admin, tel, TypePoste.Lavage, 20m);
        Assert.Equal(0, await BonsDisponibles(tel, offres.Offres[0].Id));

        await VoitureAsync(admin, tel, TypePoste.Lavage, 20m);

        Assert.Equal(1, await BonsDisponibles(tel, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Lavage_offert_utilise_montant_zero_et_pas_de_tampon()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        for (var i = 0; i < 5; i++)
            await VoitureAsync(admin, tel, TypePoste.Lavage, 20m);
        var sixieme = await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");

        var avantage = Assert.Single(await Avantages(admin, sixieme));
        Assert.Equal(HttpStatusCode.OK, (await Utiliser(admin, sixieme, avantage.GetProperty("ref").GetString()!)).StatusCode);
        Assert.Equal(0m, await Montant(sixieme));
        await AvancerAsync(admin, sixieme, "Payee");

        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == tel);
        Assert.Equal(1, await db.Bons.CountAsync(b => b.ClientId == client.Id)); // le lavage offert n'a rien rapporté
        var p = await db.Passages.SingleAsync(x => x.Id == sixieme);
        Assert.Equal((20m, 0m), (p.MontantAvantRemise!.Value, p.MontantTtc!.Value));
    }

    [Fact]
    public async Task Premier_detailing_moins_20_puis_trois_lavages()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, PremierDetailing(), ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var detailing = await VoitureAsync(admin, tel, TypePoste.Detailing, 180m, "Recue");

        var remise = Assert.Single(await Avantages(admin, detailing));
        Assert.Equal(HttpStatusCode.OK, (await Utiliser(admin, detailing, remise.GetProperty("ref").GetString()!)).StatusCode);
        Assert.Equal(144m, await Montant(detailing));
        await AvancerAsync(admin, detailing, "Payee");

        // Les offres se cumulent : le detailing remisé donne quand même les 3 lavages.
        Assert.Equal(3, await BonsDisponibles(tel, offres.Offres[1].Id));
    }

    [Fact]
    public async Task Premier_detailing_une_seule_fois()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, PremierDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        await VoitureAsync(admin, tel, TypePoste.Detailing, 180m);

        var second = await VoitureAsync(admin, tel, TypePoste.Detailing, 180m, "Recue");

        Assert.Empty(await Avantages(admin, second));
    }

    [Fact]
    public async Task Utiliser_deux_fois_un_seul_avantage()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne(), PremierDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Detailing, 100m, "Recue");
        var refs = (await Avantages(admin, passage)).Select(a => a.GetProperty("ref").GetString()!).ToList();
        Assert.Equal(2, refs.Count);

        var reponses = await Task.WhenAll(Utiliser(admin, passage, refs[0]), Utiliser(admin, passage, refs[1]));

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.Conflict);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(1, await db.Bons.CountAsync(b => b.PassageUtiliseId == passage));
    }

    [Fact]
    public async Task Deux_bons_en_meme_temps_un_seul_pose_sans_erreur()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        await VoitureAsync(admin, tel, TypePoste.Detailing, 180m);
        for (var essai = 0; essai < 5; essai++)
        {
            var lavage = await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");
            var refs = (await Avantages(admin, lavage)).Select(a => a.GetProperty("ref").GetString()!).Take(2).ToList();
            if (refs.Count < 2)
                break;

            var reponses = await Task.WhenAll(Utiliser(admin, lavage, refs[0]), Utiliser(admin, lavage, refs[1]));

            Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.Conflict);
            await admin.DeleteAsync($"/api/gerant/passages/{lavage}/avantage"); // rend le bon pour l'essai suivant
        }
    }

    [Fact]
    public async Task Avantage_d_un_autre_poste_refuse()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, PremierDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var lavage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 20m, "Recue");

        Assert.Empty(await Avantages(admin, lavage));
        Assert.Equal(HttpStatusCode.BadRequest, (await Utiliser(admin, lavage, $"offre:{offres.Offres[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Retirer_avant_prete_restaure_le_montant_et_refuse_apres()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 40m, "Recue");
        var reference = Assert.Single(await Avantages(admin, passage)).GetProperty("ref").GetString()!;
        await Utiliser(admin, passage, reference);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/gerant/passages/{passage}/avantage")).StatusCode);
        Assert.Equal(40m, await Montant(passage));
        Assert.Single(await Avantages(admin, passage)); // la campagne est de nouveau disponible

        await Utiliser(admin, passage, reference);
        await AvancerAsync(admin, passage, "Prete");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/gerant/passages/{passage}/avantage")).StatusCode);
    }

    [Fact]
    public async Task Montant_change_remise_recalculee()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 40m, "Recue");
        await Utiliser(admin, passage, Assert.Single(await Avantages(admin, passage)).GetProperty("ref").GetString()!);
        Assert.Equal(34m, await Montant(passage));

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 60m })).EnsureSuccessStatusCode();

        Assert.Equal(51m, await Montant(passage));
    }

    [Fact]
    public async Task Avantage_sur_voiture_sans_prix_remise_calculee_a_prete()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        // Voiture enregistrée sans prix : le comptoir le saisit à « prête ».
        var creation = await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = NumeroAuHasard(), nom = "Ali", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            travaux = "Lavage", poste = "Lavage", dureeMinutes = 30,
        });
        var passage = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var reference = Assert.Single(await Avantages(admin, passage)).GetProperty("ref").GetString()!;

        Assert.Equal(HttpStatusCode.OK, (await Utiliser(admin, passage, reference)).StatusCode);
        Assert.Null(await Montant(passage));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/gerant/passages/{passage}/avantage")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Utiliser(admin, passage, reference)).StatusCode);

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 40m })).EnsureSuccessStatusCode();

        await using var db = baseDeTest.CreerContexte();
        var p = await db.Passages.SingleAsync(x => x.Id == passage);
        Assert.Equal((40m, 34m), (p.MontantAvantRemise!.Value, p.MontantTtc!.Value));
    }

    private async Task<int> BonsTotal(string telephone, int offreId)
    {
        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == telephone);
        return await db.Bons.CountAsync(b => b.ClientId == client.Id && b.OffreId == offreId);
    }

    [Fact]
    public async Task Correction_apres_un_lavage_utilise_garde_trois_lavages()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var detailing = await VoitureAsync(admin, tel, TypePoste.Detailing, 18m);
        var lavage = await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");
        Assert.Equal(HttpStatusCode.OK, (await Utiliser(admin, lavage, (await Avantages(admin, lavage))[0].GetProperty("ref").GetString()!)).StatusCode);
        await AvancerAsync(admin, lavage, "Payee");

        // L'admin corrige une faute de frappe sur le prix du detailing.
        (await admin.PutAsJsonAsync($"/api/gerant/passages/{detailing}/correction", new { montantTtc = 180m, poste = "Detailing" })).EnsureSuccessStatusCode();

        Assert.Equal(3, await BonsTotal(tel, offres.Offres[0].Id));
        Assert.Equal(2, await BonsDisponibles(tel, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Repayer_le_cinquieme_apres_bon_utilise_pas_de_second_bon()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var lavages = new List<Guid>();
        for (var i = 0; i < 5; i++)
            lavages.Add(await VoitureAsync(admin, tel, TypePoste.Lavage, 20m));
        var sixieme = await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");
        await Utiliser(admin, sixieme, Assert.Single(await Avantages(admin, sixieme)).GetProperty("ref").GetString()!);
        await AvancerAsync(admin, sixieme, "Payee");

        await AvancerAsync(admin, lavages[4], "Prete"); // annule le paiement du 5e
        await AvancerAsync(admin, lavages[4], "Payee");

        Assert.Equal(1, await BonsTotal(tel, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Annuler_paiement_d_une_voiture_remisee_avec_le_prix_normal()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 40m, "Recue");
        await Utiliser(admin, passage, Assert.Single(await Avantages(admin, passage)).GetProperty("ref").GetString()!);
        await AvancerAsync(admin, passage, "Payee");

        // L'écran Atelier renvoie le prix normal saisi (40), pas le montant remisé (34).
        var annulation = await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 40m });

        Assert.Equal(HttpStatusCode.OK, annulation.StatusCode);
        Assert.Equal(34m, await Montant(passage));
    }

    [Fact]
    public async Task Prete_a_zero_sans_lavage_offert_refuse()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 0m, "Recue");

        var reponse = await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Annulation_retire_bons_non_utilises()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var detailing = await VoitureAsync(admin, tel, TypePoste.Detailing, 180m);
        Assert.Equal(3, await BonsDisponibles(tel, offres.Offres[0].Id));

        var annulation = await admin.PutAsJsonAsync($"/api/gerant/passages/{detailing}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.OK, annulation.StatusCode);
        Assert.False((await annulation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bonDejaUtilise").GetBoolean());
        Assert.Equal(0, await BonsDisponibles(tel, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Annulation_bon_deja_utilise_reste()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var detailing = await VoitureAsync(admin, tel, TypePoste.Detailing, 180m);
        var lavage = await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");
        await Utiliser(admin, lavage, (await Avantages(admin, lavage))[0].GetProperty("ref").GetString()!);

        var annulation = await admin.PutAsJsonAsync($"/api/gerant/passages/{detailing}/etape", new { etape = "Prete" });

        Assert.True((await annulation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bonDejaUtilise").GetBoolean());
        Assert.Equal(0, await BonsDisponibles(tel, offres.Offres[0].Id));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(1, await db.Bons.CountAsync(b => b.PassageUtiliseId == lavage));
    }

    [Fact]
    public async Task Correction_poste_reevalue_les_bons()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var passage = await VoitureAsync(admin, tel, TypePoste.Lavage, 180m);
        Assert.Equal(0, await BonsDisponibles(tel, offres.Offres[0].Id));

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/correction", new { montantTtc = 180m, poste = "Detailing" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(3, await BonsDisponibles(tel, offres.Offres[0].Id));

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/correction", new { montantTtc = 180m, poste = "Lavage" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(0, await BonsDisponibles(tel, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Carte_complete_le_51e_n_entre_pas()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte(max: 1));
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var premier = NumeroAuHasard();
        var second = NumeroAuHasard();
        await VoitureAsync(admin, premier, TypePoste.Lavage, 20m);
        for (var i = 0; i < 5; i++)
            await VoitureAsync(admin, second, TypePoste.Lavage, 20m);
        for (var i = 0; i < 4; i++)
            await VoitureAsync(admin, premier, TypePoste.Lavage, 20m);

        Assert.Equal(1, await BonsDisponibles(premier, offres.Offres[0].Id));
        Assert.Equal(0, await BonsDisponibles(second, offres.Offres[0].Id));
    }

    [Fact]
    public async Task Comptoir_coche_accepte_offres()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");

        var reponse = await admin.PutAsJsonAsync($"/api/gerant/clients/{Uri.EscapeDataString(tel)}/accepte-offres", new { accepte = true });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == tel);
        Assert.True(client.AccepteOffres);
        Assert.NotNull(client.AccepteOffresLe);
    }

    [Fact]
    public async Task Liste_atelier_montre_avantage_et_nombre()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 40m, "Recue");

        var avant = (await admin.GetFromJsonAsync<List<JsonElement>>("/api/gerant/passages"))!.Single(p => p.GetProperty("id").GetGuid() == passage);
        Assert.Equal(1, avant.GetProperty("nombreAvantages").GetInt32());
        await Utiliser(admin, passage, Assert.Single(await Avantages(admin, passage)).GetProperty("ref").GetString()!);

        var apres = (await admin.GetFromJsonAsync<List<JsonElement>>("/api/gerant/passages"))!.Single(p => p.GetProperty("id").GetGuid() == passage);
        Assert.Equal("Aïd test", apres.GetProperty("avantage").GetString());
        Assert.Equal(40m, apres.GetProperty("montantAvantRemise").GetDecimal());
    }
}
