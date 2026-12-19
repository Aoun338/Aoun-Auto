using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Diagnostic.IA;
using AounAuto.Tests.Api;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Diagnostic;

[Collection("Base")]
public class DiagnosticApiTests(BaseDeTestFixture baseDeTest)
{
    /// <summary>Modèle de test : renvoie le texte donné, comme un vrai modèle.</summary>
    private sealed class ModeleTest(string reponse, bool payant = false) : IModeleDiagnostic
    {
        public string Fournisseur => "test";
        public bool Payant => payant;
        public int Appels { get; private set; }

        public Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct)
        {
            Appels++;
            return Task.FromResult(new SortieModele(reponse, Fournisseur, "modele-test", 100, 50, payant ? 0.01m : 0m));
        }

        public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct) =>
            Task.FromResult(new SortieModele(
                """{"lisible":true,"champs":[{"nom":"marque","valeur":"Peugeot","confiance":"haute"},{"nom":"modele","valeur":"208","confiance":"moyenne"}]}""",
                Fournisseur, "modele-test", 10, 10, 0m));
    }

    private static string Plaque() => $"{Random.Shared.Next(100, 260)} TU {Random.Shared.Next(1000, 9999)}";

    private static async Task<JsonElement> Json(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, $"{(int)reponse.StatusCode} {await reponse.Content.ReadAsStringAsync()}");
        return await reponse.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<Guid> FicheAsync(HttpClient client, string plaque)
    {
        var fiche = await Json(await client.PostAsJsonAsync("/api/diagnostic/vehicules", new { plaque }));
        return fiche.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> DossierAsync(HttpClient client, Guid ficheId, string plainte = "Voyant moteur allumé, trou à l'accélération") =>
        (await Json(await client.PostAsJsonAsync("/api/diagnostic/dossiers", new { ficheId, plainte, kilometrage = 182000 }))).GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> ObservationAsync(HttpClient client, Guid id, string type, string texte, string? valeur = null, string? unite = null,
        string moment = "AvantReparation") =>
        client.PostAsJsonAsync($"/api/diagnostic/dossiers/{id}/observations", new { type, texte, valeur, unite, moment });

    [Fact]
    public async Task Registre_plaque_vehicule_saisie_vin_et_confirmation()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var plaque = Plaque();
        var id = await FicheAsync(admin, plaque);

        // Même plaque, autre écriture : même fiche.
        Assert.Equal(id, await FicheAsync(admin, plaque.Replace(" ", "-").ToLowerInvariant()));
        var trouvee = await admin.GetFromJsonAsync<JsonElement>($"/api/diagnostic/vehicules?plaque={Uri.EscapeDataString(plaque)}");
        Assert.Equal(id, trouvee.GetProperty("id").GetGuid());
        Assert.True(trouvee.GetProperty("serie").GetInt32() > 0);

        // Le VIN ajoute la marque, à confirmer.
        var fiche = await Json(await admin.PostAsJsonAsync($"/api/diagnostic/vehicules/{id}/champs", new { nom = "vin", valeur = "VF3XXXXXXXX123456" }));
        var marque = fiche.GetProperty("champs").EnumerateArray().Single(c => c.GetProperty("nom").GetString() == "marque");
        Assert.Equal("Peugeot", marque.GetProperty("valeurs")[0].GetProperty("valeur").GetString());
        Assert.Null(marque.GetProperty("valeurRetenue").GetString()); // rien n'est retenu sans confirmation
        Assert.False(marque.GetProperty("confirme").GetBoolean());
        var champId = marque.GetProperty("valeurs")[0].GetProperty("id").GetGuid();
        fiche = await Json(await admin.PostAsync($"/api/diagnostic/vehicules/{id}/champs/{champId}/confirmer", null));
        Assert.True(fiche.GetProperty("champs").EnumerateArray().Single(c => c.GetProperty("nom").GetString() == "marque").GetProperty("confirme").GetBoolean());
        // Une information confirmée ne se retire pas.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/diagnostic/vehicules/{id}/champs/{champId}/rejeter", null)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/diagnostic/vehicules/{id}/champs", new { nom = "vin", valeur = "ABC" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/diagnostic/vehicules/{id}/champs", new { nom = "inconnu", valeur = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/diagnostic/vin/ABC")).StatusCode);
        Assert.Equal("Renault", (await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/vin/VF1RFB00X56789012")).GetProperty("constructeur").GetString());
    }

    [Fact]
    public async Task Carte_grise_lue_donne_des_propositions_a_confirmer()
    {
        using var factory = new ApiFactory(baseDeTest) { Remplacements = s => s.AddScoped<IModeleDiagnostic>(_ => new ModeleTest("{}")) };
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await FicheAsync(admin, Plaque());

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
        using var formulaire = new MultipartFormDataContent { { new ByteArrayContent(png), "photo", "carte.png" } };
        var resultat = await Json(await admin.PostAsync($"/api/diagnostic/vehicules/{id}/carte-grise", formulaire));
        Assert.True(resultat.GetProperty("lisible").GetBoolean());
        Assert.Equal(2, resultat.GetProperty("champsProposes").GetInt32());
        Assert.All(resultat.GetProperty("fiche").GetProperty("champs").EnumerateArray(), c => Assert.False(c.GetProperty("confirme").GetBoolean()));

        // Un fichier qui n'est pas une image est refusé.
        using var texte = new MultipartFormDataContent { { new ByteArrayContent("bonjour"u8.ToArray()), "photo", "carte.png" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/diagnostic/vehicules/{id}/carte-grise", texte)).StatusCode);
    }

    [Fact]
    public async Task Dossier_complet_en_simulation_jusqu_au_cas_confirme()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var ficheId = await FicheAsync(admin, Plaque());
        await admin.PostAsJsonAsync($"/api/diagnostic/vehicules/{ficheId}/champs", new { nom = "marque", valeur = "Volkswagen" });
        var id = await DossierAsync(admin, ficheId);

        var dossier = await Json(await ObservationAsync(admin, id, "CodeDefaut", "p0101"));
        Assert.Equal("P0101", dossier.GetProperty("observations")[0].GetProperty("texte").GetString());

        dossier = await Json(await admin.PostAsync($"/api/diagnostic/dossiers/{id}/analyser", null));
        var analyse = dossier.GetProperty("derniereAnalyse");
        Assert.Equal("simulation", analyse.GetProperty("fournisseur").GetString());
        var hypothese = analyse.GetProperty("resultat").GetProperty("hypotheses")[0];
        Assert.Contains("P0101", hypothese.GetProperty("composant").GetString());
        Assert.Contains("Débitmètre", hypothese.GetProperty("explication").GetString()); // définition tirée de la base locale
        Assert.StartsWith("Hypothèse technique", hypothese.GetProperty("statut").GetString());

        // Confirmer sans mesure : refusé.
        var cloture = new { causeConfirmee = "Débitmètre d'air encrassé", travauxRealises = "Remplacement du débitmètre", symptomeDisparu = true, essaiRoutier = "10 km OK" };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/diagnostic/dossiers/{id}/clore", cloture)).StatusCode);

        (await ObservationAsync(admin, id, "Mesure", "Débit d'air au ralenti", "1,2", "g/s")).EnsureSuccessStatusCode();
        dossier = await Json(await admin.PostAsJsonAsync($"/api/diagnostic/dossiers/{id}/clore", cloture));
        Assert.Equal("Confirme", dossier.GetProperty("etat").GetString());

        // Le cas confirmé entre dans la base de connaissances, trouvable par code et par texte.
        var cas = await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/connaissances?code=P0101&marque=Volkswagen");
        Assert.Contains(cas.EnumerateArray(), f => f.GetProperty("type").GetString() == "CasConfirme" && f.GetProperty("dossierId").GetGuid() == id);
        var texte = await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/connaissances?q=débitmètre encrassé");
        Assert.Contains(texte.EnumerateArray(), f => f.GetProperty("dossierId").ValueKind != JsonValueKind.Null && f.GetProperty("dossierId").GetGuid() == id);

        // Dossier clos : plus d'analyse ni de nouvelle clôture.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/diagnostic/dossiers/{id}/analyser", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/diagnostic/dossiers/{id}/clore", cloture)).StatusCode);
        Assert.Contains((await admin.GetFromJsonAsync<JsonElement>($"/api/diagnostic/dossiers?ficheId={ficheId}")).EnumerateArray(),
            d => d.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task Reponse_du_modele_verifiee_par_le_code()
    {
        const string reponse = """
            Voici mon analyse : {"resume":"Mélange pauvre","hypotheses":[
              {"composant":"Prise d'air après le débitmètre","preuves_pour":["P0171"],"niveau":"forte",
               "test":{"description":"Test fumigène","valeur_attendue":"Correction de richesse < 10 %"}},
              {"composant":"Pompe à carburant","preuves_pour":[],"niveau":"forte"}],
             "conclusion_possible":true,"conclusion":"Prise d'air"}
            """;
        var modele = new ModeleTest(reponse);
        using var factory = new ApiFactory(baseDeTest) { Remplacements = s => s.AddScoped<IModeleDiagnostic>(_ => modele) };
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await DossierAsync(admin, await FicheAsync(admin, Plaque()));
        await ObservationAsync(admin, id, "CodeDefaut", "P0171");

        var resultat = (await Json(await admin.PostAsync($"/api/diagnostic/dossiers/{id}/analyser", null))).GetProperty("derniereAnalyse").GetProperty("resultat");
        var h = resultat.GetProperty("hypotheses");
        Assert.Equal(VerificationAnalyse.ValeurNonSourcee, h[0].GetProperty("valeurAttendue").GetString());
        Assert.Equal("faible", h[1].GetProperty("niveau").GetString());
        Assert.False(resultat.GetProperty("conclusionPossible").GetBoolean());
        Assert.Contains(resultat.GetProperty("avertissementsSecurite").EnumerateArray(), a => a.GetString()!.StartsWith("Circuit de carburant"));
        Assert.Equal(3, resultat.GetProperty("controles").GetArrayLength());
    }

    [Fact]
    public async Task Budget_atteint_refuse_le_modele_payant()
    {
        var modele = new ModeleTest("{}", payant: true);
        using var factory = new ApiFactory(baseDeTest)
        {
            Remplacements = s =>
            {
                s.AddScoped<IModeleDiagnostic>(_ => modele);
                s.Configure<OptionsDiagnostic>(o => o.BudgetMensuelUsd = 0m);
            },
        };
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await DossierAsync(admin, await FicheAsync(admin, Plaque()));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/diagnostic/dossiers/{id}/analyser", null)).StatusCode);
        Assert.Equal(0, modele.Appels);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/diagnostic/dossiers/{id}/comparer", null)).StatusCode); // banc coupé
        var etat = await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/etat");
        Assert.True(etat.GetProperty("payant").GetBoolean());
        Assert.False(etat.GetProperty("comparaisonActive").GetBoolean());
    }

    [Fact]
    public async Task Connaissance_ajoutee_exige_une_source_et_s_invalide_sans_disparaitre()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var sansSource = new { titre = "Bulletin", contenu = "Texte", source = "", niveau = 3, code = "P0300" };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/diagnostic/connaissances", sansSource)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/diagnostic/connaissances", sansSource with { source = "x", niveau = 5 })).StatusCode); // niveau des cas confirmés

        var fiche = await Json(await admin.PostAsJsonAsync("/api/diagnostic/connaissances", sansSource with { source = "Bulletin constructeur n° 12", titre = "Ratés à froid bobine" }));
        var id = fiche.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/diagnostic/connaissances/{id}/invalider", null)).StatusCode);
        Assert.DoesNotContain((await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/connaissances?code=P0300")).EnumerateArray(), f => f.GetProperty("id").GetGuid() == id);
        Assert.Contains((await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/connaissances?code=P0300&invalidees=true")).EnumerateArray(), f => f.GetProperty("id").GetGuid() == id);

        // Les définitions de la norme ne s'invalident pas.
        var norme = (await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/connaissances?code=P0300")).EnumerateArray().First(f => f.GetProperty("commune").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/diagnostic/connaissances/{norme.GetProperty("id").GetGuid()}/invalider", null)).StatusCode);
    }

    [Fact]
    public async Task Dossier_ouvert_depuis_l_atelier_garde_les_liens()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var vehicule = Guid.NewGuid();
        var passage = Guid.NewGuid();
        var fiche = await Json(await admin.PostAsJsonAsync("/api/diagnostic/vehicules", new { plaque = Plaque(), vehiculeAtelierId = vehicule }));
        Assert.Equal(vehicule, fiche.GetProperty("vehiculeAtelierId").GetGuid());
        var dossier = await Json(await admin.PostAsJsonAsync("/api/diagnostic/dossiers",
            new { ficheId = fiche.GetProperty("id").GetGuid(), plainte = "Vidange + bruit au freinage", passageAtelierId = passage }));
        Assert.Equal(passage, dossier.GetProperty("passageAtelierId").GetGuid());
        var etat = await admin.GetFromJsonAsync<JsonElement>("/api/diagnostic/etat");
        Assert.Equal("simulation", etat.GetProperty("fournisseur").GetString());
        Assert.Equal(JsonValueKind.Null, etat.GetProperty("ollama").ValueKind);
    }

    [Fact]
    public async Task Formulaire_enregistre_toute_la_fiche_d_un_coup()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await FicheAsync(admin, Plaque());
        var champs = new Dictionary<string, string?>
        {
            ["marque"] = "Peugeot", ["modele"] = "208", ["motorisation"] = "1.2 PureTech 82 ch", ["energie"] = "Essence",
            ["boite"] = "Manuelle", ["premiere-circulation"] = "15/03/2019", ["vin"] = "VF3CCHMZ6KT123456", ["cylindree"] = "1199",
            ["puissance-fiscale"] = "5", ["code-moteur"] = null,
        };
        static JsonElement? Champ(JsonElement f, string nom) =>
            f.GetProperty("champs").EnumerateArray().Where(c => c.GetProperty("nom").GetString() == nom).Cast<JsonElement?>().FirstOrDefault();
        static string? Retenue(JsonElement f, string nom) => Champ(f, nom)?.GetProperty("valeurRetenue").GetString();

        var fiche = await Json(await admin.PutAsJsonAsync($"/api/diagnostic/vehicules/{id}/identite", new { champs }));
        Assert.Equal("208", Retenue(fiche, "modele"));
        Assert.Equal("1199", Retenue(fiche, "cylindree"));
        Assert.Null(Champ(fiche, "code-moteur")); // vide = rien
        Assert.Empty(fiche.GetProperty("manquants").EnumerateArray());
        // La marque déduite du VIN (Peugeot) est la même : pas de doublon.
        Assert.Single(Champ(fiche, "marque")!.Value.GetProperty("valeurs").EnumerateArray());

        // Renvoyer le même formulaire n'ajoute rien ; un VIN faux bloque tout l'enregistrement.
        fiche = await Json(await admin.PutAsJsonAsync($"/api/diagnostic/vehicules/{id}/identite", new { champs }));
        Assert.Single(Champ(fiche, "modele")!.Value.GetProperty("valeurs").EnumerateArray());
        champs["modele"] = "2008";
        champs["vin"] = "ABC";
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/diagnostic/vehicules/{id}/identite", new { champs })).StatusCode);
        fiche = await admin.GetFromJsonAsync<JsonElement>($"/api/diagnostic/vehicules/{id}");
        Assert.Equal("208", Retenue(fiche, "modele"));
    }

    [Fact]
    public async Task Acces_par_profil()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        async Task<HttpClient> Compte(string role)
        {
            var numero = ApiFactory.NumeroAuHasard();
            (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "X", role })).EnsureSuccessStatusCode();
            return await factory.ClientConnecteAsync(numero);
        }
        Assert.Equal(HttpStatusCode.OK, (await (await Compte("mecanicien")).GetAsync("/api/diagnostic/dossiers")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await Compte("gerant")).GetAsync("/api/diagnostic/dossiers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Compte("lavagiste")).GetAsync("/api/diagnostic/dossiers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Compte("employe")).GetAsync("/api/diagnostic/dossiers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/diagnostic/dossiers")).StatusCode);
    }
}
