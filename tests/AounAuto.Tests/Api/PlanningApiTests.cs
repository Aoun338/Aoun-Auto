using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Planning de l'atelier : répartition, absence, choix à la main, annulation et créneau libéré.</summary>
[Collection("Base")]
public class PlanningApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private const int Lavage = 2, Vidange = 9;

    /// <summary>Mardi 1er décembre 2026, 9 h 10 en Tunisie.</summary>
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 1, 8, 10, 0, TimeSpan.Zero));
    private readonly EnvoiFactice _envoi = new();

    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.RendezVous.ExecuteDeleteAsync();
        await db.Passages.ExecuteDeleteAsync();
        await db.Planning.ExecuteDeleteAsync();
        await db.Presences.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => InitializeAsync();

    private ApiFactory Factory() => new(baseDeTest, _horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private static DateTimeOffset Tunis(int jour, double heure) => new DateTimeOffset(2026, 12, jour, 0, 0, 0, TimeSpan.FromHours(1)).AddHours(heure);

    private static async Task<Guid> EmployeAsync(HttpClient admin, string nom, string poste, int jour, string? telephone = null)
    {
        var reponse = await admin.PostAsJsonAsync("/api/personnel/employes", new { nom, telephone, postes = new[] { poste } });
        reponse.EnsureSuccessStatusCode();
        var id = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await admin.PutAsJsonAsync($"/api/personnel/planning/{id}/2026-12-{jour:00}", new { poste, debut = "08:00:00", fin = "18:00:00" })).EnsureSuccessStatusCode();
        return id;
    }

    private async Task<Guid> RdvAsync(DateTimeOffset debut, int service = Lavage, StatutRdv statut = StatutRdv.Valide, string nom = "Amira")
    {
        await using var db = baseDeTest.CreerContexte();
        var maintenant = _horloge.GetUtcNow();
        var client = new Client { Telephone = ApiFactory.NumeroAuHasard(), Nom = nom, CreeLe = maintenant };
        db.Conversations.Add(new Conversation { Client = client, DernierMessageLe = maintenant, DernierMessageClientLe = maintenant });
        var rdv = new DemandeRdv { Client = client, ServiceId = service, Debut = debut.ToUniversalTime(), Fin = debut.AddHours(1).ToUniversalTime(), Statut = statut, CreeLe = maintenant,
            TraiteLe = maintenant };
        db.RendezVous.Add(rdv);
        await db.SaveChangesAsync();
        return rdv.Id;
    }

    private static Task<JsonElement> PlanningAsync(HttpClient client, int jour) => client.GetFromJsonAsync<JsonElement>($"/api/gerant/planning/2026-12-{jour:00}");

    private static JsonElement Travail(JsonElement planning, Guid id) => planning.GetProperty("travaux").EnumerateArray()
        .Single(t => (t.GetProperty("rdvId").ValueKind == JsonValueKind.Null ? t.GetProperty("passageId") : t.GetProperty("rdvId")).GetGuid() == id);

    private static string? Texte(JsonElement e, string nom) => e.GetProperty(nom).GetString();

    [Fact]
    public async Task Une_absence_change_la_personne_et_le_dit()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ali = await EmployeAsync(admin, "Ali", "Lavage", 2);
        var rdv = await RdvAsync(Tunis(2, 10));
        var enAttente = await RdvAsync(Tunis(2, 12), statut: StatutRdv.EnAttente);
        Assert.Equal("Ali", Texte(Travail(await PlanningAsync(admin, 2), rdv), "employe"));
        await EmployeAsync(admin, "Sami", "Lavage", 2);

        (await admin.PutAsJsonAsync($"/api/personnel/presences/{ali}/2026-12-02", new { statut = "Malade" })).EnsureSuccessStatusCode();
        var planning = await PlanningAsync(admin, 2);

        var travail = Travail(planning, rdv);
        Assert.Equal(("Sami", "Ali est malade"), (Texte(travail, "employe"), Texte(travail, "note")));
        Assert.Equal("À valider", Texte(Travail(planning, enAttente), "etat"));
        Assert.Null(Texte(Travail(planning, enAttente), "employe"));
    }

    [Fact]
    public async Task Sans_personne_au_poste_le_planning_et_la_page_du_matin_alertent()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await EmployeAsync(admin, "Ali", "Lavage", 1);
        var rdv = await RdvAsync(Tunis(1, 11), Vidange);

        Assert.Contains("Personne de présent", Texte(Travail(await PlanningAsync(admin, 1), rdv), "alerte"));
        var matin = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/matin");
        Assert.Contains(matin.GetProperty("decisions").EnumerateArray(), d => Texte(d, "lien") == "/planning");
    }

    [Fact]
    public async Task Sans_equipe_prevue_aucune_alerte()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var rdv = await RdvAsync(Tunis(3, 11));

        var planning = await PlanningAsync(admin, 3);

        Assert.False(planning.GetProperty("equipePrevue").GetBoolean());
        Assert.Null(Texte(Travail(planning, rdv), "alerte"));
    }

    [Fact]
    public async Task Choix_a_la_main_garde_puis_rendu_a_l_appli()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await EmployeAsync(admin, "Ali", "Lavage", 2);
        var sami = await EmployeAsync(admin, "Sami", "Lavage", 2);
        var karim = await EmployeAsync(admin, "Karim", "Mecanique", 2);
        var rdv = await RdvAsync(Tunis(2, 10));
        Assert.Equal("Ali", Texte(Travail(await PlanningAsync(admin, 2), rdv), "employe"));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/gerant/planning/personne", new { rdvId = rdv, employeId = karim })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/gerant/planning/personne", new { rdvId = rdv, employeId = sami })).StatusCode);
        var choisi = Travail(await PlanningAsync(admin, 2), rdv);
        Assert.Equal("Sami", Texte(choisi, "employe"));
        Assert.True(choisi.GetProperty("manuelle").GetBoolean());

        await admin.PutAsJsonAsync("/api/gerant/planning/personne", new { rdvId = rdv, employeId = (Guid?)null });
        Assert.Equal("Ali", Texte(Travail(await PlanningAsync(admin, 2), rdv), "employe"));
    }

    [Fact]
    public async Task La_voiture_arrivee_garde_la_personne_du_rendez_vous_et_son_poste_le_voit()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Sami", role = "lavagiste" })).EnsureSuccessStatusCode();
        await EmployeAsync(admin, "Ali", "Lavage", 1);
        var sami = await EmployeAsync(admin, "Sami", "Lavage", 1, numero);
        var rdv = await RdvAsync(Tunis(1, 10));
        await admin.PutAsJsonAsync("/api/gerant/planning/personne", new { rdvId = rdv, employeId = sami });
        Guid passage;
        await using (var db = baseDeTest.CreerContexte())
        {
            var client = (await db.RendezVous.SingleAsync(r => r.Id == rdv)).ClientId;
            var p = new Passage { ClientId = client, Vehicule = new Vehicule { ClientId = client, Immatriculation = "100 TU 1" }, Travaux = "Lavage", ServiceId = Lavage,
                Poste = TypePoste.Lavage, RecueLe = _horloge.GetUtcNow(), FinPrevueLe = _horloge.GetUtcNow().AddHours(1) };
            db.Passages.Add(p);
            await db.SaveChangesAsync();
            passage = p.Id;
        }

        var planning = await PlanningAsync(admin, 1);

        Assert.Equal("Sami", Texte(Travail(planning, passage), "employe"));
        Assert.Single(planning.GetProperty("travaux").EnumerateArray()); // le rendez-vous n'est plus affiché à part
        var lavagiste = await factory.ClientConnecteAsync(numero);
        var voiture = (await lavagiste.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("voitures").EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == passage);
        Assert.True(voiture.GetProperty("pourMoi").GetBoolean());
    }

    [Fact]
    public async Task Annuler_libere_le_creneau_et_propose_un_client_a_avancer()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var annule = await RdvAsync(Tunis(2, 10));
        var plusTard = await RdvAsync(Tunis(3, 15), nom: "Bilel");
        var aRappeler = await RdvAsync(Tunis(2, 9), statut: StatutRdv.ARappeler, nom: "Chaima");
        await RdvAsync(Tunis(3, 9), Vidange, nom: "Mécanique"); // autre poste

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/gerant/rdv/{annule}/annuler", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/gerant/rdv/{annule}/annuler", new { })).StatusCode);
        Assert.Empty(_envoi.Envoyes); // aucun message pour une annulation

        var libere = Assert.Single((await PlanningAsync(admin, 2)).GetProperty("liberes").EnumerateArray());
        Assert.Equal([aRappeler, plusTard], libere.GetProperty("candidats").EnumerateArray().Select(c => c.GetProperty("rdvId").GetGuid()));

        var deplace = await admin.PostAsJsonAsync($"/api/gerant/rdv/{plusTard}/deplacer", new { debut = Tunis(2, 10) });
        Assert.Equal(HttpStatusCode.OK, deplace.StatusCode);
        Assert.Single(_envoi.Envoyes); // le client reçoit sa nouvelle heure
        var apres = await PlanningAsync(admin, 2);
        Assert.Empty(apres.GetProperty("liberes").EnumerateArray());
        Assert.Equal("Attendue", Texte(Travail(apres, plusTard), "etat"));
    }

    [Fact]
    public async Task Deplacer_refuse_une_heure_prise_ou_un_jour_ferme()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var rdv = await RdvAsync(Tunis(2, 10));
        await RdvAsync(Tunis(2, 14));

        var departs = (await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/rdv/{rdv}/creneaux?jour=2026-12-02")).EnumerateArray()
            .ToDictionary(d => d.GetProperty("debut").GetDateTimeOffset(), d => d.GetProperty("libre").GetBoolean());
        Assert.False(departs[Tunis(2, 14)]);
        Assert.True(departs[Tunis(2, 10.5)]); // chevauche seulement sa propre place

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/gerant/rdv/{rdv}/deplacer", new { debut = Tunis(2, 14) })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/gerant/rdv/{rdv}/deplacer", new { debut = Tunis(6, 10) })).StatusCode); // dimanche
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/gerant/rdv/{rdv}/deplacer", new { debut = Tunis(2, 10.5) })).StatusCode);
    }
}
