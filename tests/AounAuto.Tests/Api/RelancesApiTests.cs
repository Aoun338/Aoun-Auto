using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Relances;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Relances d'entretien : qui rappeler, l'envoi, les boutons du client et les réglages.</summary>
[Collection("Base")]
public class RelancesApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private const int Vidange = 9, Diagnostic = 10;

    /// <summary>Mardi 1er décembre 2026, 9 h 10 en Tunisie.</summary>
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 1, 8, 10, 0, TimeSpan.Zero));
    private readonly EnvoiFactice _envoi = new();

    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.RendezVous.ExecuteDeleteAsync();
        await db.Passages.ExecuteDeleteAsync();
        await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.RelancesAutomatiques, false).SetProperty(x => x.RelanceJoursAvant, 14));
        await db.RythmesEntretien.ExecuteDeleteAsync();
        db.RythmesEntretien.Add(new RythmeEntretien { ServiceId = Vidange, Mois = 6 });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => InitializeAsync();

    private ApiFactory Factory(IEnvoiWhatsApp? envoi = null) => new(baseDeTest, _horloge) { Remplacements = s => s.AddSingleton(envoi ?? _envoi) };

    private sealed record Voiture(Guid Passage, Guid Client, Guid Vehicule, string Telephone);

    private static string Plaque() => $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}";

    /// <summary>Un passage payé il y a <paramref name="jours"/> jours.</summary>
    private async Task<Voiture> VenueAsync(int jours, int? service = Vidange, bool offres = true, string? plaque = null, Voiture? encore = null,
        (int Km, int? ProchainKm, DateOnly? Prochaine)? compteRendu = null, TypePoste poste = TypePoste.Mecanique)
    {
        var le = _horloge.GetUtcNow().AddDays(-jours);
        await using var db = baseDeTest.CreerContexte();
        var passage = new Passage { Travaux = "Entretien", ServiceId = service, Etape = EtapePassage.Payee, Poste = poste, RecueLe = le, FinPrevueLe = le.AddHours(1), PayeeLe = le };
        if (encore is null)
        {
            passage.Client = new Client { Telephone = ApiFactory.NumeroAuHasard(), Nom = "Amira", AccepteOffres = offres, CreeLe = le };
            passage.Vehicule = new Vehicule { Client = passage.Client, Immatriculation = plaque ?? Plaque(), Modele = "Clio" };
        }
        else
            (passage.ClientId, passage.VehiculeId) = (encore.Client, encore.Vehicule);
        db.Passages.Add(passage);
        await db.SaveChangesAsync();
        if (compteRendu is { } c)
        {
            var rendu = CompteRenduMecanique.Creer(passage.Id);
            rendu.Remplir(c.Km, null, "Vidange", null, "Plaquettes avant bientôt usées", c.ProchainKm, c.Prochaine, "Karim", le);
            db.ComptesRendusMecanique.Add(rendu);
            await db.SaveChangesAsync();
        }
        return new Voiture(passage.Id, passage.ClientId, passage.VehiculeId, encore?.Telephone ?? passage.Client.Telephone);
    }

    private static async Task<List<JsonElement>> DusAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/gerant/relances")).GetProperty("aRappeler").EnumerateArray().ToList();

    private static Guid Id(JsonElement e) => e.GetProperty("passageId").GetGuid();

    private async Task<RelanceEntretien?> RelanceAsync(Guid passage)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.RelancesEntretien.AsNoTracking().SingleOrDefaultAsync(r => r.PassageId == passage);
    }

    [Fact]
    public async Task Liste_les_echeances_proches_et_oublie_les_autres()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var retard = await VenueAsync(200);
        var bientot = await VenueAsync(175); // 6 mois : dans 8 jours
        await VenueAsync(100); // dans 3 mois
        await VenueAsync(400, service: Diagnostic); // pas de rythme
        var note = await VenueAsync(60, service: Diagnostic, compteRendu: (40_000, null, new DateOnly(2026, 12, 5)));
        // Vidange refaite depuis : l'ancienne échéance ne compte plus.
        var refaite = await VenueAsync(300);
        await VenueAsync(20, encore: refaite);

        var dus = await DusAsync(admin);

        Assert.Equal([retard.Passage, note.Passage, bientot.Passage], dus.Select(Id));
        Assert.Equal("DateNotee", dus[1].GetProperty("source").GetString());
        Assert.Equal("Plaquettes avant bientôt usées", dus[1].GetProperty("aFairePlusTard").GetString());
    }

    [Fact]
    public async Task Pas_de_rappel_si_la_voiture_est_la_ou_si_un_rendez_vous_est_pris()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ici = await VenueAsync(200);
        var vient = await VenueAsync(200);
        await using (var db = baseDeTest.CreerContexte())
        {
            var maintenant = _horloge.GetUtcNow();
            db.Passages.Add(new Passage { ClientId = ici.Client, VehiculeId = ici.Vehicule, Travaux = "Lavage", Etape = EtapePassage.EnCours, RecueLe = maintenant, FinPrevueLe = maintenant.AddHours(1) });
            db.RendezVous.Add(new DemandeRdv { ClientId = vient.Client, ServiceId = Vidange, Debut = maintenant.AddDays(2), Fin = maintenant.AddDays(2).AddHours(1), CreeLe = maintenant });
            await db.SaveChangesAsync();
        }

        Assert.Empty(await DusAsync(admin));
    }

    [Fact]
    public async Task Voiture_vendue_on_previent_le_nouveau_proprietaire()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var plaque = Plaque();
        await VenueAsync(200, plaque: plaque);
        var nouveau = await VenueAsync(30, service: 1, plaque: plaque.Replace(" ", ""), poste: TypePoste.Lavage);

        Assert.Equal(nouveau.Client, Assert.Single(await DusAsync(admin)).GetProperty("clientId").GetGuid());
    }

    [Fact]
    public async Task Envoi_une_seule_fois_avec_trois_boutons_et_un_creneau()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var v = await VenueAsync(200);

        var apercu = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/relances/{v.Passage}/apercu");
        Assert.Contains("Vidange", apercu.GetProperty("texte").GetString());
        Assert.Empty(_envoi.Boutons);

        // Double appui : un seul message.
        var reponses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.PostAsJsonAsync($"/api/gerant/relances/{v.Passage}/envoyer", new { })));

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        var message = Assert.Single(_envoi.Boutons);
        Assert.Equal((v.Telephone, ServiceRelances.Modele), (message.Telephone, message.Modele));
        Assert.Equal(5, message.Parametres.Count);
        Assert.Equal(3, message.Charges.Count);
        Assert.NotNull((await RelanceAsync(v.Passage))!.CreneauPropose);
        Assert.Empty(await DusAsync(admin));
        // Six mois plus tard, sans nouvelle visite, la même échéance ne revient pas.
        _horloge.Advance(TimeSpan.FromDays(180));
        Assert.Empty(await DusAsync(admin));
    }

    [Fact]
    public async Task Sans_accord_aucun_message_mais_le_garage_peut_appeler()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var v = await VenueAsync(200, offres: false);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/gerant/relances/{v.Passage}/envoyer", new { })).StatusCode);
        Assert.Equal(0, (await (await admin.PostAsJsonAsync("/api/gerant/relances/envoyer", new { })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("partis").GetInt32());
        Assert.Empty(_envoi.Boutons);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/gerant/relances/{v.Passage}/classer", new { etat = "Envoyee" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/gerant/relances/{v.Passage}/classer", new { etat = "Appelee" })).StatusCode);
        Assert.Empty(await DusAsync(admin));
    }

    [Fact]
    public async Task Envoi_en_echec_reste_sur_la_page()
    {
        using var factory = Factory(new EnvoiEnPanne());
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var v = await VenueAsync(200);

        var envoi = await (await admin.PostAsJsonAsync("/api/gerant/relances/envoyer", new { })).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal((0, 1), (envoi.GetProperty("partis").GetInt32(), envoi.GetProperty("echecs").GetInt32()));
        var du = Assert.Single(await DusAsync(admin));
        Assert.Equal(v.Passage, Id(du));
        Assert.StartsWith("échec", du.GetProperty("echec").GetString());
    }

    [Fact]
    public async Task Envoi_du_matin_seulement_si_active_et_pas_les_vieux_retards()
    {
        using var factory = Factory();
        async Task Matin()
        {
            using var portee = factory.Services.CreateScope();
            await portee.ServiceProvider.GetRequiredService<ServiceRelances>().ExecuterAsync(CancellationToken.None);
        }
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var recent = await VenueAsync(190);
        await VenueAsync(500);
        await Matin();
        Assert.Empty(_envoi.Boutons);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/relances",
            new { automatiques = true, joursAvant = 14, rythmes = new[] { new { serviceId = Vidange, mois = 6 } } })).StatusCode);
        await Matin();
        await Matin();

        Assert.Equal(recent.Telephone, Assert.Single(_envoi.Boutons).Telephone);
        // Un dimanche, le garage est fermé : rien ne part.
        await VenueAsync(190);
        _horloge.SetUtcNow(new DateTimeOffset(2026, 12, 6, 8, 0, 0, TimeSpan.Zero));
        await Matin();
        Assert.Single(_envoi.Boutons);
    }

    private string Bouton(string de, string charge, string texte) => JsonSerializer.Serialize(new
    {
        entry = new[] { new { changes = new[] { new { value = new { messages = new[] { new
        {
            from = de.TrimStart('+'), id = $"wamid.{Guid.NewGuid():N}", timestamp = _horloge.GetUtcNow().ToUnixTimeSeconds().ToString(),
            type = "button", button = new { payload = charge, text = texte },
        } } } } } } },
    });

    private async Task<(Voiture Voiture, IReadOnlyList<string> Charges)> RelanceEnvoyeeAsync(ApiFactory factory)
    {
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var v = await VenueAsync(200);
        (await admin.PostAsJsonAsync($"/api/gerant/relances/{v.Passage}/envoyer", new { })).EnsureSuccessStatusCode();
        return (v, _envoi.Boutons.Single(b => b.Telephone == v.Telephone).Charges);
    }

    [Fact]
    public async Task Bouton_reserver_cree_une_demande_que_le_gerant_valide()
    {
        using var factory = Factory();
        var (v, charges) = await RelanceEnvoyeeAsync(factory);

        (await WebhookApiTests.PosterAsync(factory.CreateClient(), Bouton(v.Telephone, charges[0], "Réserver"))).EnsureSuccessStatusCode();

        await using var db = baseDeTest.CreerContexte();
        var rdv = await db.RendezVous.AsNoTracking().SingleAsync(r => r.ClientId == v.Client);
        Assert.Equal((StatutRdv.EnAttente, Vidange, (Guid?)v.Vehicule), (rdv.Statut, rdv.ServiceId, rdv.VehiculeId));
        Assert.Equal((await RelanceAsync(v.Passage))!.CreneauPropose, rdv.Debut);
        Assert.Contains("transmise au garage", _envoi.Envoyes.Last(e => e.Telephone == v.Telephone).Texte);
        // La page montre le rendez-vous né du rappel.
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var faite = (await admin.GetFromJsonAsync<JsonElement>("/api/gerant/relances")).GetProperty("faites").EnumerateArray().Single(f => Id(f) == v.Passage);
        Assert.Contains("à valider", faite.GetProperty("rendezVous").GetString());
    }

    [Fact]
    public async Task Bouton_reserver_quand_le_creneau_est_pris_propose_d_autres_heures()
    {
        using var factory = Factory();
        var (v, charges) = await RelanceEnvoyeeAsync(factory);
        var creneau = (await RelanceAsync(v.Passage))!.CreneauPropose!.Value;
        await using (var db = baseDeTest.CreerContexte())
        {
            db.RendezVous.Add(new DemandeRdv { Client = new Client { Telephone = ApiFactory.NumeroAuHasard(), CreeLe = creneau }, ServiceId = Vidange, Debut = creneau,
                Fin = creneau.AddHours(1), Statut = StatutRdv.Valide, CreeLe = creneau });
            await db.SaveChangesAsync();
        }

        await WebhookApiTests.PosterAsync(factory.CreateClient(), Bouton(v.Telephone, charges[0], "Réserver"));

        var reponse = _envoi.Envoyes.Last(e => e.Telephone == v.Telephone).Texte;
        Assert.Contains("n'est plus disponible", reponse);
        Assert.Contains("Créneaux libres", reponse);
    }

    [Fact]
    public async Task Bouton_stop_desinscrit_le_client()
    {
        using var factory = Factory();
        var (v, charges) = await RelanceEnvoyeeAsync(factory);

        await WebhookApiTests.PosterAsync(factory.CreateClient(), Bouton(v.Telephone, charges[2], "Ne plus recevoir"));

        await using var db = baseDeTest.CreerContexte();
        Assert.False((await db.Clients.AsNoTracking().SingleAsync(c => c.Id == v.Client)).AccepteOffres);
        Assert.Contains("ne recevrez plus", _envoi.Envoyes.Last(e => e.Telephone == v.Telephone).Texte);
    }

    [Fact]
    public async Task Le_bouton_d_un_autre_client_ne_reserve_rien()
    {
        using var factory = Factory();
        var (_, charges) = await RelanceEnvoyeeAsync(factory);

        await WebhookApiTests.PosterAsync(factory.CreateClient(), Bouton(ApiFactory.NumeroAuHasard(), charges[0], "Réserver"));

        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.RendezVous.AnyAsync());
    }

    [Fact]
    public async Task Reglages_reserves_a_l_admin_et_verifies()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Chef", role = "gerant" })).EnsureSuccessStatusCode();
        var gerant = await factory.ClientConnecteAsync(numero);
        var comptoirNumero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, comptoirNumero);
        var comptoir = await factory.ClientConnecteAsync(comptoirNumero);
        object Corps(int jours, int mois) => new { automatiques = false, joursAvant = jours, rythmes = new[] { new { serviceId = Vidange, mois } } };

        Assert.Equal(HttpStatusCode.OK, (await gerant.GetAsync("/api/gerant/relances")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/relances")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PutAsJsonAsync("/api/admin/relances", Corps(7, 12))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/relances", Corps(61, 12))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/relances", Corps(7, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/relances", Corps(7, 12))).StatusCode);
        await VenueAsync(200); // vidange tous les 12 mois maintenant
        Assert.Empty(await DusAsync(admin));
    }
}
