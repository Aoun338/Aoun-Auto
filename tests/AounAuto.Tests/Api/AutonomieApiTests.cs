using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Api.Travail;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

/// <summary>Fiches de travail, historique, blocages, routines et remplaçant : l'atelier avance sans l'admin.</summary>
[Collection("Base")]
public class AutonomieApiTests(BaseDeTestFixture baseDeTest)
{
    private const int ServiceVidange = 9, ServiceLavage = 1;
    private readonly EnvoiFactice _envoi = new();

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private static async Task<(HttpClient Client, Guid Id, string Numero)> CompteAsync(ApiFactory factory, HttpClient admin, string role, string nom)
    {
        var numero = ApiFactory.NumeroAuHasard();
        var reponse = await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom, role });
        reponse.EnsureSuccessStatusCode();
        return (await factory.ClientConnecteAsync(numero), (await LireAsync(reponse)).GetProperty("id").GetGuid(), numero);
    }

    private static Task<JsonElement> LireAsync(HttpResponseMessage reponse) => reponse.Content.ReadFromJsonAsync<JsonElement>();

    private static string PlaqueAuHasard() => $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}";

    private static async Task<Guid> PassageAsync(HttpClient admin, string poste, int? serviceId, string? plaque = null, string telephone = "")
    {
        var reponse = await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = telephone == "" ? $"9{Random.Shared.Next(1000000, 9999999)}" : telephone, nom = "Client secret", immatriculation = plaque ?? PlaqueAuHasard(),
            modele = "Clio", travaux = "Travaux", montantTtc = 40m, poste, dureeMinutes = 60, serviceId,
        });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await LireAsync(reponse)).GetProperty("id").GetGuid();
    }

    /// <summary>Active les deux règles du garage pendant un test ; la fixture les coupe pour les autres.</summary>
    private static async Task AvecReglesAsync(HttpClient admin, Func<Task> test)
    {
        (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = true, controleObligatoire = true })).EnsureSuccessStatusCode();
        try
        {
            await test();
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = false, controleObligatoire = false })).EnsureSuccessStatusCode();
        }
    }

    private static Task<JsonElement> FicheAsync(HttpClient client, Guid passage) => client.GetFromJsonAsync<JsonElement>($"/api/poste/voitures/{passage}/fiche");

    private static async Task<string> ErreurAsync(HttpResponseMessage reponse) => (await LireAsync(reponse)).GetProperty("erreur").GetString()!;

    private static async Task ToutCocherAsync(HttpClient client, Guid passage)
    {
        foreach (var e in (await FicheAsync(client, passage)).GetProperty("etapes").EnumerateArray())
            (await client.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{e.GetProperty("id").GetGuid()}", new { statut = "Faite" })).EnsureSuccessStatusCode();
    }

    private static async Task ToutConformeAsync(HttpClient client, Guid passage)
    {
        var fiche = await client.GetFromJsonAsync<JsonElement>($"/api/qualite/passages/{passage}");
        var reponses = fiche.GetProperty("points").EnumerateArray().Select(p => new { pointId = p.GetProperty("id").GetInt32(), resultat = "Conforme" }).ToList();
        (await client.PutAsJsonAsync($"/api/qualite/passages/{passage}/reponses", new { reponses })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Le_garage_demarre_avec_les_deux_regles_actives_et_une_methode_par_prestation()
    {
        await using var db = baseDeTest.CreerContexte();
        var defaut = new AounAuto.Domain.Garage.ReglagesGarage();
        Assert.True(defaut.EtapesObligatoires && defaut.ControleQualiteObligatoire);
        var sans = await db.Services.Where(s => s.PrestationCle != null && !db.EtapesTravail.Any(e => e.ServiceId == s.Id)).Select(s => s.Nom).ToListAsync();
        Assert.Equal(["Autres travaux"], sans); // suit la méthode générale de la mécanique
        var phares = await db.Services.SingleAsync(s => s.PrestationCle == "renovation-phares");
        Assert.True(await db.EtapesTravail.Where(e => e.ServiceId == phares.Id).AllAsync(e => e.Poste == AounAuto.Domain.Garage.TypePoste.Detailing));
        // Aucune étape de lavage extérieur dans un lavage intérieur.
        Assert.False(await db.EtapesTravail.AnyAsync(e => e.Section == "Extérieur" && db.Services.Any(s => s.Id == e.ServiceId && s.PrestationCle == "lavage-interieur")));
        Assert.Equal(3, await db.EtapesTravail.Where(e => e.ServiceId == null).Select(e => e.Poste).Distinct().CountAsync());
    }

    /// <summary>Vitres teintées : masquée au départ, jamais de prix inventé, et le contrôle ne demande pas de vérifier un lavage.</summary>
    [Fact]
    public async Task Les_vitres_teintees_arrivent_masquees_avec_leur_controle()
    {
        await using var db = baseDeTest.CreerContexte();
        var vitres = await db.Services.SingleAsync(s => s.PrestationCle == "vitres-teintees");
        Assert.False(vitres.Actif);
        Assert.Null(vitres.PrixTtc);
        Assert.Null(vitres.DureeMinutes);
        var points = AounAuto.Domain.Qualite.PointControle.Applicables(await db.PointsControle.AsNoTracking().Where(p => p.Id <= 34).ToListAsync(),
            AounAuto.Domain.Garage.TypePoste.Detailing, vitres.Id);
        Assert.Equal([1, 2, 3, 4, 5, 8, 19], points.Select(p => p.Id).Order());
    }

    /// <summary>Un moment se relit à une pause : court, sans doublon, et d'un seul tenant.</summary>
    [Fact]
    public async Task Chaque_methode_se_lit_par_moments_courts()
    {
        await using var db = baseDeTest.CreerContexte();
        var methodes = (await db.EtapesTravail.AsNoTracking().Where(e => e.Id >= 10000 && e.Actif).OrderBy(e => e.Ordre).ToListAsync())
            .GroupBy(e => (e.ServiceId, e.Poste)).Where(m => m.Key.Poste != AounAuto.Domain.Garage.TypePoste.Mecanique).ToList();
        Assert.True(methodes.Count >= 13);
        foreach (var m in methodes)
        {
            Assert.Equal(m.Count(), m.Select(e => e.Libelle).Distinct().Count());
            var sections = m.Select(e => e.Section).ToList();
            Assert.Equal(sections.Distinct().Count(), 1 + sections.Zip(sections.Skip(1)).Count(p => p.First != p.Second));
            Assert.All(m.GroupBy(e => e.Section), s => Assert.InRange(s.Count(), 1, 10));
        }
        // Un siège chauffant ou à airbag ne se trempe pas : le repérer est obligatoire avant tout nettoyage intérieur de detailing.
        var interieurs = await db.Services.Where(s => s.PrestationCle == "nettoyage-vapeur" || s.PrestationCle == "detailing-interieur" || s.PrestationCle == "detailing-complet").Select(s => s.Id).ToListAsync();
        Assert.All(interieurs, id => Assert.Contains(methodes.Single(m => m.Key.ServiceId == id), e => e.Securite && e.Libelle.Contains("airbag")));
    }

    [Fact]
    public async Task Lavage_du_debut_a_prete_sans_l_admin()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (lavagiste, _, _) = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var (qualite, _, _) = await CompteAsync(factory, admin, "qualite", "Nour");
        var (comptoir, _, _) = await CompteAsync(factory, admin, "employe", "Leila");
        var (apprenti, _, _) = await CompteAsync(factory, admin, "apprenti", "Yassine");
        var passage = await PassageAsync(admin, "Lavage", ServiceLavage);

        await AvecReglesAsync(admin, async () =>
        {
            Assert.Contains("Commencez", await ErreurAsync(await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)));

            // Deux appuis sur « Commencer » ne copient la méthode qu'une fois.
            await Task.WhenAll(lavagiste.PostAsync($"/api/poste/voitures/{passage}/commencer", null), lavagiste.PostAsync($"/api/poste/voitures/{passage}/commencer", null));
            var fiche = await FicheAsync(lavagiste, passage);
            var etapes = fiche.GetProperty("etapes").EnumerateArray().ToList();
            Assert.True(etapes.Count >= 8);
            Assert.Equal(etapes.Count, etapes.Select(e => e.GetProperty("libelle").GetString()).Distinct().Count());
            Assert.DoesNotContain("Client secret", fiche.GetRawText());

            // Une seule étape cochée : le départ au contrôle est refusé et dit ce qui manque.
            var premiere = etapes[0].GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.Forbidden, (await apprenti.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{premiere}", new { statut = "Faite" })).StatusCode);
            var cochee = await LireAsync(await lavagiste.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{premiere}", new { statut = "Faite" }));
            Assert.Equal("Ali", cochee.GetProperty("par").GetString());
            Assert.Contains($"{etapes.Count - 1} étape(s)", await ErreurAsync(await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)));

            await ToutCocherAsync(lavagiste, passage);
            Assert.Equal(HttpStatusCode.NoContent, (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await lavagiste.PutAsJsonAsync($"/api/poste/voitures/{passage}/etapes/{premiere}", new { statut = "AFaire" })).StatusCode);

            // Contrôle : tout point sans réponse bloque la validation ; le contrôleur voit le travail fait, coché trop vite.
            Assert.Equal(HttpStatusCode.BadRequest, (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/valider", new { })).StatusCode);
            await ToutConformeAsync(qualite, passage);
            var controle = await LireAsync(await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/valider", new { }));
            Assert.Equal("Valide", controle.GetProperty("voiture").GetProperty("statut").GetString());
            Assert.True(controle.GetProperty("cocheesTropVite").GetBoolean());

            Assert.Equal(HttpStatusCode.OK, (await comptoir.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete" })).StatusCode);
            var suivi = await admin.GetFromJsonAsync<JsonElement>("/api/admin/autonomie");
            Assert.Contains(suivi.GetProperty("septJours").EnumerateArray(), p => p.GetProperty("titre").GetString()!.Contains("cochées trop vite"));
        });
    }

    [Fact]
    public async Task Lavagiste_confirme_un_moment_d_un_coup_sauf_les_etapes_de_securite()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (lavagiste, _, _) = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var (mecanicien, _, _) = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var passage = await PassageAsync(admin, "Lavage", ServiceLavage);
        (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/commencer", null)).EnsureSuccessStatusCode();
        var url = $"/api/poste/voitures/{passage}/blocs";

        Assert.Contains("sécurité", await ErreurAsync(await lavagiste.PutAsJsonAsync(url, new { section = "Préparation" })));
        var etapes = await LireAsync(await lavagiste.PutAsJsonAsync(url, new { section = "Extérieur" }));
        Assert.All(etapes.EnumerateArray(), e => Assert.Equal(e.GetProperty("section").GetString() == "Extérieur" ? "Faite" : "AFaire", e.GetProperty("statut").GetString()));
        Assert.Contains(etapes.EnumerateArray(), e => e.GetProperty("par").GetString() == "Ali");

        // La mécanique reste cochée une par une, et le lavage aussi si l'admin le choisit.
        var mecanique = await PassageAsync(admin, "Mecanique", ServiceVidange);
        (await mecanicien.PostAsync($"/api/poste/voitures/{mecanique}/commencer", null)).EnsureSuccessStatusCode();
        Assert.Contains("une par une", await ErreurAsync(await mecanicien.PutAsJsonAsync($"/api/poste/voitures/{mecanique}/blocs", new { section = "Vidange" })));
        (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = false, controleObligatoire = false, validerParBloc = false })).EnsureSuccessStatusCode();
        try
        {
            Assert.Contains("une par une", await ErreurAsync(await lavagiste.PutAsJsonAsync(url, new { section = "Extérieur" })));
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/autonomie/regles", new { etapesObligatoires = false, controleObligatoire = false, validerParBloc = true })).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Le_poste_voit_ce_qui_revient_souvent_et_ses_reussites()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (lavagiste, _, _) = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var (qualite, _, _) = await CompteAsync(factory, admin, "qualite", "Nour");
        await using (var db = baseDeTest.CreerContexte())
            await db.DefautsReleves.ExecuteDeleteAsync();

        async Task<Guid> LaverAsync(bool defaut)
        {
            var passage = await PassageAsync(admin, "Lavage", ServiceLavage);
            (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/commencer", null)).EnsureSuccessStatusCode();
            await ToutCocherAsync(lavagiste, passage);
            (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).EnsureSuccessStatusCode();
            if (defaut)
            {
                (await qualite.PutAsJsonAsync($"/api/qualite/passages/{passage}/reponses", new { reponses = new[] { new { pointId = 8, resultat = "NonConforme", note = "arrière" } } })).EnsureSuccessStatusCode();
                (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/retouche", new { })).EnsureSuccessStatusCode();
                (await lavagiste.PostAsync($"/api/poste/voitures/{passage}/terminer", null)).EnsureSuccessStatusCode();
            }
            await ToutConformeAsync(qualite, passage);
            (await qualite.PostAsJsonAsync($"/api/qualite/passages/{passage}/valider", new { })).EnsureSuccessStatusCode();
            return passage;
        }
        await LaverAsync(true);
        var suivante = await PassageAsync(admin, "Lavage", ServiceLavage);
        Assert.Empty((await FicheAsync(lavagiste, suivante)).GetProperty("souventRepris").EnumerateArray()); // une fois n'est pas souvent
        await LaverAsync(true);
        await LaverAsync(false);

        Assert.Contains("Vitres", Assert.Single((await FicheAsync(lavagiste, suivante)).GetProperty("souventRepris").EnumerateArray()).GetString());
        var reussites = (await lavagiste.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("reussites");
        Assert.Equal((3, 1), (reussites.GetProperty("controlees").GetInt32(), reussites.GetProperty("premierCoup").GetInt32()));
        var autre = (await admin.GetFromJsonAsync<JsonElement>("/api/poste")).GetProperty("reussites");
        Assert.Equal(0, autre.GetProperty("controlees").GetInt32());
    }

    [Fact]
    public async Task Prete_sans_controle_seulement_par_un_responsable_avec_un_motif()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (gerant, _, _) = await CompteAsync(factory, admin, "gerant", "Sami");
        var (comptoir, _, _) = await CompteAsync(factory, admin, "employe", "Leila");
        var passage = await PassageAsync(admin, "Lavage", ServiceLavage);
        await AvecReglesAsync(admin, async () =>
        {
            var url = $"/api/gerant/passages/{passage}/etape";
            Assert.Equal(HttpStatusCode.Conflict, (await gerant.PutAsJsonAsync(url, new { etape = "Prete" })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await comptoir.PutAsJsonAsync(url, new { etape = "Prete", motifException = "Client pressé" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await gerant.PutAsJsonAsync(url, new { etape = "Prete", motifException = "Client pressé" })).StatusCode);
            var suivi = (await admin.GetFromJsonAsync<JsonElement>("/api/admin/autonomie")).GetProperty("septJours").GetRawText();
            Assert.Contains("Client pressé", JsonSerializer.Deserialize<JsonElement>(suivi).EnumerateArray().Select(p => p.GetProperty("texte").GetString()).Aggregate((a, b) => a + b));
        });
    }

    [Fact]
    public async Task Mecanique_compte_rendu_obligatoire_et_garde_dans_l_historique_de_la_plaque()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (mecanicien, _, _) = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var plaque = PlaqueAuHasard();
        var premier = await PassageAsync(admin, "Mecanique", ServiceVidange, plaque);

        await AvecReglesAsync(admin, async () =>
        {
            (await mecanicien.PostAsync($"/api/poste/voitures/{premier}/commencer", null)).EnsureSuccessStatusCode();
            var securite = (await FicheAsync(mecanicien, premier)).GetProperty("etapes").EnumerateArray().First(e => e.GetProperty("securite").GetBoolean());
            Assert.Equal(HttpStatusCode.BadRequest, (await mecanicien.PutAsJsonAsync(
                $"/api/poste/voitures/{premier}/etapes/{securite.GetProperty("id").GetGuid()}", new { statut = "NonConcerne", note = "pas envie" })).StatusCode);
            await ToutCocherAsync(mecanicien, premier);
            Assert.Contains("compte rendu", await ErreurAsync(await mecanicien.PostAsync($"/api/poste/voitures/{premier}/terminer", null)));
            Assert.Equal(HttpStatusCode.OK, (await mecanicien.PutAsJsonAsync($"/api/poste/voitures/{premier}/compte-rendu", new
            {
                kilometrage = 90000, travauxFaits = "Vidange et filtre", pieces = "Filtre W712", aFairePlusTard = "Plaquettes avant", prochainKilometrage = 100000,
            })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await mecanicien.PostAsync($"/api/poste/voitures/{premier}/terminer", null)).StatusCode);
        });

        // La voiture revient avec un autre propriétaire et la plaque écrite sans espaces.
        await using (var db = baseDeTest.CreerContexte())
            await db.Passages.Where(p => p.Id == premier).ExecuteUpdateAsync(p => p.SetProperty(x => x.RecueLe, x => x.RecueLe.AddDays(-30)));
        var second = await PassageAsync(admin, "Mecanique", ServiceVidange, plaque.Replace(" ", ""));
        var fiche = await FicheAsync(mecanicien, second);
        var avant = Assert.Single(fiche.GetProperty("historique").EnumerateArray());
        Assert.Equal("Plaquettes avant", avant.GetProperty("compteRendu").GetProperty("aFairePlusTard").GetString());
        Assert.Equal("Karim", avant.GetProperty("compteRendu").GetProperty("par").GetString());
        Assert.DoesNotContain("Client secret", fiche.GetRawText());
        Assert.DoesNotContain("montant", fiche.GetRawText(), StringComparison.OrdinalIgnoreCase);

        // Compteur qui recule : à confirmer.
        var url = $"/api/poste/voitures/{second}/compte-rendu";
        Assert.Equal(HttpStatusCode.Conflict, (await mecanicien.PutAsJsonAsync(url, new { kilometrage = 9100, travauxFaits = "Freins" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mecanicien.PutAsJsonAsync(url, new { kilometrage = 9100, travauxFaits = "Freins", confirmer = true })).StatusCode);

        // Le comptoir retrouve la voiture par sa plaque ; pas le mécanicien.
        var trouvees = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/vehicules?recherche={Uri.EscapeDataString(plaque.ToLowerInvariant())}");
        var id = trouvees.EnumerateArray().First().GetProperty("id").GetGuid();
        var historique = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/vehicules/{id}/historique");
        Assert.Equal(2, historique.GetProperty("passages").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await mecanicien.GetAsync("/api/gerant/vehicules")).StatusCode);
    }

    [Fact]
    public async Task Blocage_signale_puis_reponse_au_poste()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (mecanicien, _, _) = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var (lavagiste, _, _) = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var (gerant, _, numeroGerant) = await CompteAsync(factory, admin, "gerant", "Sami");
        var passage = await PassageAsync(admin, "Mecanique", ServiceVidange);

        Assert.Equal(HttpStatusCode.NotFound, (await lavagiste.PostAsJsonAsync($"/api/poste/voitures/{passage}/signalements", new { type = "Autre", texte = "?" })).StatusCode);
        var reponse = await mecanicien.PostAsJsonAsync($"/api/poste/voitures/{passage}/signalements", new { type = "PieceManquante", texte = "Pas de filtre\nW712" });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var id = (await LireAsync(reponse)).GetProperty("id").GetGuid();
        Assert.Contains(_envoi.Modeles, m => m.Modele == TravailEndpoints.ModeleSignalement && m.Telephone == numeroGerant && m.Parametres[1].EndsWith("Pas de filtre W712"));

        var matin = await gerant.GetFromJsonAsync<JsonElement>("/api/gerant/matin");
        Assert.Contains(matin.GetProperty("decisions").EnumerateArray(), d => d.GetProperty("sorte").GetString() == "PosteBloque");
        Assert.Equal(HttpStatusCode.Forbidden, (await mecanicien.PostAsJsonAsync($"/api/gerant/signalements/{id}/reponse", new { reponse = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await gerant.PostAsJsonAsync($"/api/gerant/signalements/{id}/reponse", new { reponse = "Prends-le chez le fournisseur" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await gerant.PostAsJsonAsync($"/api/gerant/signalements/{id}/reponse", new { reponse = "encore" })).StatusCode);
        Assert.Equal("Prends-le chez le fournisseur", (await FicheAsync(mecanicien, passage)).GetProperty("signalements")[0].GetProperty("reponse").GetString());
    }

    [Fact]
    public async Task Remplacant_a_les_acces_du_gerant_seulement_pendant_l_absence()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (comptoir, id, numero) = await CompteAsync(factory, admin, "employe", "Leila");
        var (mecanicien, _, _) = await CompteAsync(factory, admin, "mecanicien", "Karim");
        var jour = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(1)).DateTime);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/rdv")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync("/api/admin/autonomie/absence", new { du = jour, au = jour, remplacantId = id })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/autonomie/absence", new { du = jour, au = jour, remplacantId = Guid.NewGuid() })).StatusCode);
        var reponse = await admin.PostAsJsonAsync("/api/admin/autonomie/absence", new { du = jour, au = jour.AddDays(3), remplacantId = id, accepterRendezVous = false });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var absence = (await LireAsync(reponse)).GetProperty("id").GetGuid();
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync("/api/gerant/rdv")).StatusCode);
            Assert.Contains("rendez-vous", (await comptoir.GetFromJsonAsync<string[]>("/api/moi/modules"))!);
            // L'argent et les règles restent à l'admin.
            foreach (var url in new[] { "/api/admin/droits", "/api/gerant/comptes", "/api/admin/autonomie", "/api/admin/etapes" })
                Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync(url)).StatusCode);

            var passage = await PassageAsync(admin, "Mecanique", ServiceVidange);
            (await mecanicien.PostAsJsonAsync($"/api/poste/voitures/{passage}/signalements", new { type = "PanneMateriel", texte = "Pont bloqué" })).EnsureSuccessStatusCode();
            Assert.Contains(_envoi.Modeles, m => m.Telephone == numero && m.Modele == TravailEndpoints.ModeleSignalement);
            Assert.Equal("Leila", (await admin.GetFromJsonAsync<JsonElement>("/api/admin/autonomie")).GetProperty("absence").GetProperty("remplacant").GetString());
        }
        finally
        {
            (await admin.DeleteAsync($"/api/admin/autonomie/absence/{absence}")).EnsureSuccessStatusCode();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/rdv")).StatusCode);
    }

    [Fact]
    public async Task Routines_du_jour_cochees_par_l_equipe_et_modifiees_par_l_admin()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (comptoir, _, _) = await CompteAsync(factory, admin, "employe", "Leila");
        var (apprenti, _, _) = await CompteAsync(factory, admin, "apprenti", "Yassine");
        Assert.Equal(HttpStatusCode.Forbidden, (await apprenti.GetAsync("/api/routines")).StatusCode);

        var tache = (await comptoir.GetFromJsonAsync<JsonElement>("/api/routines")).GetProperty("taches")[0].GetProperty("id").GetInt32();
        async Task<string?> ParAsync() => (await comptoir.GetFromJsonAsync<JsonElement>("/api/routines")).GetProperty("taches").EnumerateArray()
            .Single(t => t.GetProperty("id").GetInt32() == tache).GetProperty("par").GetString();
        (await comptoir.PutAsJsonAsync($"/api/routines/{tache}", new { faite = true })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/routines/{tache}", new { faite = true })).EnsureSuccessStatusCode();
        Assert.Equal("Leila", await ParAsync());
        (await comptoir.PutAsJsonAsync($"/api/routines/{tache}", new { faite = false })).EnsureSuccessStatusCode();
        Assert.Null(await ParAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync("/api/admin/routines", new { moment = "Ouverture", libelle = "X" })).StatusCode);
        var nouvelle = await admin.PostAsJsonAsync("/api/admin/routines", new { moment = "Fermeture", libelle = "Éteindre le compresseur" });
        Assert.Equal(HttpStatusCode.Created, nouvelle.StatusCode);
        Assert.True((await LireAsync(nouvelle)).GetProperty("id").GetInt32() > 0);
    }

    [Fact]
    public async Task Admin_change_la_methode_sans_toucher_aux_voitures_commencees()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (lavagiste, _, _) = await CompteAsync(factory, admin, "lavagiste", "Ali");
        var commencee = await PassageAsync(admin, "Lavage", ServiceLavage);
        (await lavagiste.PostAsync($"/api/poste/voitures/{commencee}/commencer", null)).EnsureSuccessStatusCode();
        var avant = (await FicheAsync(lavagiste, commencee)).GetProperty("etapes").GetArrayLength();

        Assert.Equal(HttpStatusCode.Forbidden, (await lavagiste.GetAsync("/api/admin/etapes")).StatusCode);
        var reponse = await admin.PostAsJsonAsync("/api/admin/etapes", new { serviceId = ServiceLavage, poste = "Mecanique", section = "Fin", libelle = "Carton Aoun Auto au sol" });
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var id = (await LireAsync(reponse)).GetProperty("id").GetInt32();
        try
        {
            Assert.Equal(avant, (await FicheAsync(lavagiste, commencee)).GetProperty("etapes").GetArrayLength());
            var nouvelle = await PassageAsync(admin, "Lavage", ServiceLavage);
            Assert.Equal(avant + 1, (await FicheAsync(lavagiste, nouvelle)).GetProperty("etapes").GetArrayLength());
        }
        finally
        {
            (await admin.PutAsJsonAsync($"/api/admin/etapes/{id}", new { section = "Fin", libelle = "Carton", securite = false, ordre = 999, actif = false })).EnsureSuccessStatusCode();
        }
    }
}
