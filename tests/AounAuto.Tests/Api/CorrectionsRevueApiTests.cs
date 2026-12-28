using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AounAuto.Tests.Api;

/// <summary>Défauts trouvés à la revue de code du 28/12/2026 : chacun a son test pour ne pas revenir.</summary>
[Collection("Base")]
public class CorrectionsRevueApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly EnvoiFactice _envoi = new();
    private readonly List<int> _services = [];
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Services.Where(s => _services.Contains(s.Id)).ExecuteDeleteAsync();
    }

    private ApiFactory Factory(IInterceptor? intercepteur = null) => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(9)))
    {
        Remplacements = s =>
        {
            s.AddSingleton<IEnvoiWhatsApp>(_envoi);
            if (intercepteur is not null)
                s.ConfigureDbContext<AounAutoDbContext>(o => o.AddInterceptors(intercepteur));
        },
    };

    private static async Task<HttpClient> EquipeAsync(ApiFactory factory, HttpClient admin, string role)
    {
        var telephone = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone, nom = "Équipe test", role })).EnsureSuccessStatusCode();
        return await factory.ClientConnecteAsync(telephone);
    }

    private static async Task<Guid> Id(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> VoitureAsync(HttpClient client, string? telephone = null, int? serviceId = null, string plaque = "123 TU 4567") =>
        await Id(await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = telephone ?? ApiFactory.NumeroAuHasard(), nom = "Sami", immatriculation = plaque, travaux = "Lavage", poste = "Lavage",
            dureeMinutes = 60, serviceId,
        }));

    private static Task<HttpResponseMessage> EtapeAsync(HttpClient client, Guid id, string etape, decimal? montantTtc = null, string? motif = null) =>
        client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape, montantTtc, motif });

    private static async Task<JsonElement> LireVoitureAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/gerant/passages")).EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == id);

    private async Task<int> ServiceAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        var service = new Service { Categorie = Categorie.Lavage, Nom = "Lavage " + Guid.NewGuid().ToString("N")[..8], Actif = true, DureeMinutes = 60 };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        _services.Add(service.Id);
        return service.Id;
    }

    // ---- Point 5 : montant annoncé ----

    [Fact]
    public async Task Changer_un_montant_annonce_demande_un_responsable_un_motif_et_laisse_une_trace()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await EquipeAsync(factory, admin, "employe");
        var gerant = await EquipeAsync(factory, admin, "gerant");
        var id = await VoitureAsync(comptoir);
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(comptoir, id, "Prete", 100m)).StatusCode);

        // Le comptoir ne revient pas en arrière, même avec un motif ; le gérant doit en donner un.
        Assert.Equal(HttpStatusCode.BadRequest, (await EtapeAsync(comptoir, id, "EnCours", motif: "Erreur")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EtapeAsync(comptoir, id, "Recue", motif: "Erreur")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EtapeAsync(gerant, id, "EnCours")).StatusCode);
        Assert.Equal("Prete", (await LireVoitureAsync(admin, id)).GetProperty("etape").GetString());

        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(gerant, id, "EnCours", motif: "Prix mal saisi")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(comptoir, id, "Prete", 60m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(comptoir, id, "Payee")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(comptoir, id, "Payee")).StatusCode); // double clic
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(admin, id, "Prete")).StatusCode);

        await using var db = baseDeTest.CreerContexte();
        var journal = await db.JournalFinancier.AsNoTracking().Where(j => j.ObjetId == id).ToListAsync();
        Assert.Equal(2, journal.Count(j => j.Action == "Montant annoncé au client"));
        Assert.Contains(journal, j => j.Action == "Montant annoncé au client" && j.Details!.Contains("100"));
        Assert.Equal("Prix mal saisi", Assert.Single(journal, j => j.Action == "Remise à l'atelier après l'annonce").Motif);
        Assert.Single(journal, j => j.Action == "Voiture payée");
        Assert.Single(journal, j => j.Action == "Paiement annulé");
    }

    // ---- Point 6 : message accepté puis non livré ----

    private static string CorpsStatut(string idMeta, string statut) => $$$"""
        {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[{"field":"messages","value":{
          "messaging_product":"whatsapp","metadata":{"phone_number_id":"123"},
          "statuses":[{"id":"{{{idMeta}}}","status":"{{{statut}}}","timestamp":"1764270000","recipient_id":"21698100009",
            "errors":[{"code":131026,"title":"Message undeliverable"}]}]}}]}]}
        """;

    [Fact]
    public async Task Un_message_non_livre_se_voit_sur_la_voiture_et_dans_la_conversation()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin);
        (await EtapeAsync(admin, id, "Prete", 30m)).EnsureSuccessStatusCode();

        var idMeta = "wamid." + Guid.NewGuid().ToString("N");
        Guid conversation;
        await using (var db = baseDeTest.CreerContexte())
        {
            var message = await (from m in db.Messages
                                 join c in db.Conversations on m.ConversationId equals c.Id
                                 join p in db.Passages on c.ClientId equals p.ClientId
                                 where p.Id == id
                                 select m).SingleAsync();
            message.IdMeta = idMeta;
            conversation = message.ConversationId;
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await WebhookApiTests.PosterAsync(factory.CreateClient(), CorpsStatut(idMeta, "delivered"))).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await LireVoitureAsync(admin, id)).GetProperty("messageNonLivre").ValueKind);

        Assert.Equal(HttpStatusCode.OK, (await WebhookApiTests.PosterAsync(factory.CreateClient(), CorpsStatut(idMeta, "failed"))).StatusCode);
        Assert.Equal("Message undeliverable (code 131026)", (await LireVoitureAsync(admin, id)).GetProperty("messageNonLivre").GetString());
        var fil = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/conversations/{conversation}");
        Assert.Contains("131026", fil.GetProperty("messages")[0].GetProperty("echecLivraison").GetString());

        // Un message inconnu (code de connexion, alerte au gérant) ne bloque pas le webhook.
        Assert.Equal(HttpStatusCode.OK, (await WebhookApiTests.PosterAsync(factory.CreateClient(), CorpsStatut("wamid.inconnu", "failed"))).StatusCode);
    }

    // ---- Point 7 : message reçu juste avant un arrêt ----

    [Fact]
    public async Task Au_demarrage_l_agent_repond_aux_messages_restes_sans_reponse()
    {
        async Task<string> MessageAsync(StatutConversation statut, TimeSpan age, bool repondu = false)
        {
            await using var db = baseDeTest.CreerContexte();
            var le = DateTimeOffset.UtcNow - age;
            var client = new Client { Telephone = ApiFactory.NumeroAuHasard(), CreeLe = le };
            var conversation = new Conversation { Client = client, Statut = statut, DernierMessageLe = le, DernierMessageClientLe = le };
            db.Conversations.Add(conversation);
            db.Messages.Add(new MessageWhatsApp
            {
                ConversationId = conversation.Id, Sens = SensMessage.Entrant, Auteur = AuteurMessage.Client, Texte = "Bonjour", Le = le, RecuLe = le,
            });
            if (repondu)
                db.Messages.Add(new MessageWhatsApp
                {
                    ConversationId = conversation.Id, Sens = SensMessage.Sortant, Auteur = AuteurMessage.Gerant, Texte = "Oui", Le = le,
                    RecuLe = le.AddSeconds(5),
                });
            await db.SaveChangesAsync();
            return client.Telephone;
        }
        var oublie = await MessageAsync(StatutConversation.Agent, TimeSpan.FromMinutes(3));
        var auGerant = await MessageAsync(StatutConversation.Gerant, TimeSpan.FromMinutes(3));
        var tropVieux = await MessageAsync(StatutConversation.Agent, TimeSpan.FromHours(30));
        var dejaRepondu = await MessageAsync(StatutConversation.Agent, TimeSpan.FromMinutes(3), repondu: true);

        using var factory = new ApiFactory(baseDeTest) { RepriseAuDemarrage = true, Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };
        factory.CreateClient();
        for (var i = 0; i < 100 && !_envoi.Envoyes.ToList().Any(e => e.Telephone == oublie); i++)
            await Task.Delay(100);
        await Task.Delay(500);

        var servis = _envoi.Envoyes.ToList().Select(e => e.Telephone).ToList();
        Assert.Single(servis, oublie);
        Assert.DoesNotContain(auGerant, servis);
        Assert.DoesNotContain(tropVieux, servis);
        Assert.DoesNotContain(dejaRepondu, servis);
    }

    // ---- Point 8 : une seule personne ne bloque pas les autres ----

    [Fact]
    public void Une_adresse_ne_bloque_ni_la_connexion_de_l_admin_ni_les_inscriptions()
    {
        using var limiteur = new LimiteurConnexion();
        var (mechant, admin) = (IPAddress.Parse("41.226.10.20"), IPAddress.Parse("197.0.10.20"));
        for (var i = 0; i < 40; i++)
            Assert.Equal(i < LimiteurConnexion.CodesParNumeroEtAdresse, limiteur.AutoriserCode("+21699000001", mechant));
        Assert.True(limiteur.AutoriserCode("+21699000001", admin));

        for (var i = 0; i < 40; i++)
            Assert.Equal(i < LimiteurConnexion.NouveauxNumerosParAdresse, limiteur.AutoriserNouveau(mechant));
        Assert.True(limiteur.AutoriserNouveau(admin));

        for (var i = 0; i < LimiteurConnexion.EssaisParAdresse; i++)
            Assert.True(limiteur.AutoriserEssai(mechant));
        Assert.False(limiteur.AutoriserEssai(mechant));
        Assert.True(limiteur.AutoriserEssai(admin));
    }

    [Fact]
    public void Un_reseau_IPv6_compte_pour_une_seule_adresse()
    {
        using var limiteur = new LimiteurConnexion();
        for (var i = 1; i <= LimiteurConnexion.NouveauxNumerosParAdresse; i++)
            Assert.True(limiteur.AutoriserNouveau(IPAddress.Parse($"2001:db8:1:1::{i}")));
        Assert.False(limiteur.AutoriserNouveau(IPAddress.Parse("2001:db8:1:1:ffff::9")));
        Assert.True(limiteur.AutoriserNouveau(IPAddress.Parse("2001:db8:1:2::1")));
    }

    // ---- Points 9 et 10 : versements ----

    private async Task<(Guid Achat, Guid Fournisseur)> FactureAPayerAsync(HttpClient admin)
    {
        var fournisseur = await Id(await admin.PostAsJsonAsync("/api/achats/fournisseurs", new { nom = "Fournisseur " + Guid.NewGuid().ToString("N")[..8] }));
        var achat = new
        {
            fournisseurId = fournisseur, date = _jour.ToString("yyyy-MM-dd"), numeroFacture = "F-1", categorieId = 1,
            lignes = new[] { new { libelle = "Pièces", quantite = 1m, prixUnitaireHt = 100m, tauxTva = 19m, remise = 0m } },
            timbre = 0m, payePar = "Garage", modePaiement = "Virement", paye = false,
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        return (await Id(await admin.PostAsync("/api/achats", formulaire)), fournisseur);
    }

    private static async Task<decimal> ResteAsync(HttpClient admin, Guid fournisseur) =>
        (await admin.GetFromJsonAsync<JsonElement>("/api/stock/fournisseurs")).EnumerateArray()
            .Single(f => f.GetProperty("id").GetGuid() == fournisseur).GetProperty("achatsAPayer").GetDecimal();

    [Fact]
    public async Task Le_reste_d_un_fournisseur_suit_les_versements_et_un_compte_desactive_n_en_annule_pas()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var (achat, fournisseur) = await FactureAPayerAsync(admin);
        Assert.Equal(119m, await ResteAsync(admin, fournisseur));

        (await admin.PostAsJsonAsync($"/api/achats/{achat}/paiements", new { montant = 50m, mode = "Virement" })).EnsureSuccessStatusCode();
        Assert.Equal(69m, await ResteAsync(admin, fournisseur));

        Guid reglement;
        await using (var db = baseDeTest.CreerContexte())
            reglement = await db.Reglements.Where(r => r.AchatId == achat).Select(r => r.Id).SingleAsync();

        // Le comptoir a le droit de payer les fournisseurs, puis son compte est désactivé : son jeton ne sert plus à rien.
        var telephone = ApiFactory.NumeroAuHasard();
        var compte = await ApiFactory.CreerComptoirAsync(admin, telephone);
        var comptoir = await factory.ClientConnecteAsync(telephone);
        (await admin.PutAsJsonAsync($"/api/gerant/comptes/{compte}/actif", new { actif = false })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync("/api/admin/droits/employe/fournisseurs-payer", new { autorise = true })).EnsureSuccessStatusCode();
        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync($"/api/reglements/{reglement}/annuler", new { motif = "Essai" })).StatusCode);
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/admin/droits/employe/fournisseurs-payer", new { autorise = false })).EnsureSuccessStatusCode();
        }

        (await admin.PostAsJsonAsync($"/api/reglements/{reglement}/annuler", new { motif = "Erreur" })).EnsureSuccessStatusCode();
        Assert.Equal(119m, await ResteAsync(admin, fournisseur));
    }

    // ---- Point 11 : stock d'une voiture prête ----

    /// <summary>Sort une petite quantité du produit, par une autre connexion, juste avant les prochains enregistrements qui le touchent.</summary>
    private sealed class StockQuiChange(BaseDeTestFixture baseDeTest) : SaveChangesInterceptor
    {
        public Guid Produit { get; set; }
        public int Fois { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> resultat,
            CancellationToken ct = default)
        {
            if (Fois > 0 && e.Context!.ChangeTracker.Entries<AounAuto.Domain.Achats.Produit>().Any(p => p.State == EntityState.Modified))
            {
                Fois--;
                await using var db = baseDeTest.CreerContexte();
                await db.Produits.Where(p => p.Id == Produit).ExecuteUpdateAsync(p => p.SetProperty(x => x.Quantite, x => x.Quantite - 0.01m), ct);
            }
            return resultat;
        }
    }

    [Theory]
    [InlineData(1, false)] // un seul changement au même instant : le deuxième essai réussit
    [InlineData(2, true)]  // le stock bouge encore : la voiture est annoncée, et l'alerte se voit
    public async Task Le_stock_d_une_voiture_prete_est_reessaye_puis_signale(int changements, bool alerte)
    {
        var concurrence = new StockQuiChange(baseDeTest);
        using var factory = Factory(concurrence);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var service = await ServiceAsync();
        var produit = await Id(await admin.PostAsJsonAsync("/api/stock/produits",
            new { nom = "Shampoing " + Guid.NewGuid().ToString("N")[..8], categorieId = 4, unite = "Litre" }));
        await using (var db = baseDeTest.CreerContexte())
            await db.Produits.Where(p => p.Id == produit).ExecuteUpdateAsync(p => p.SetProperty(x => x.Quantite, 5m));
        (await admin.PostAsJsonAsync("/api/stock/consommations", new { serviceId = service, produitId = produit, quantiteParVoiture = 1m })).EnsureSuccessStatusCode();
        var id = await VoitureAsync(admin, serviceId: service);

        (concurrence.Produit, concurrence.Fois) = (produit, changements);
        Assert.Equal(HttpStatusCode.OK, (await EtapeAsync(admin, id, "Prete", 30m)).StatusCode);

        var voiture = await LireVoitureAsync(admin, id);
        Assert.Equal("Prete", voiture.GetProperty("etape").GetString());
        Assert.Equal(alerte, voiture.GetProperty("stockNonSorti").GetBoolean());
        await using (var db = baseDeTest.CreerContexte())
            Assert.Equal(alerte ? 0 : 1, await db.MouvementsStock.CountAsync(m => m.PassageId == id));

        if (alerte)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/stock/voitures/{id}/fiche", new { })).StatusCode);
            Assert.False((await LireVoitureAsync(admin, id)).GetProperty("stockNonSorti").GetBoolean());
        }
    }

    // ---- Point 12 : plusieurs gros fichiers ----

    [Fact]
    public async Task Une_facture_avec_plusieurs_gros_pdf_passe_sur_le_vrai_serveur_web()
    {
        using var factory = new ApiFactory(baseDeTest);
        factory.UseKestrel(0); // le serveur de test en mémoire n'applique pas la limite de taille
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(admin, ApiFactory.TelephoneGerant));
        var achat = new
        {
            date = DateTime.UtcNow.ToString("yyyy-MM-dd"), categorieId = 1, timbre = 0m, payePar = "Garage", modePaiement = "Carte", paye = true,
            lignes = new[] { new { libelle = "Pièces", quantite = 1m, prixUnitaireHt = 100m + Random.Shared.Next(1, 9999) / 1000m, tauxTva = 19m, remise = 0m } },
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        for (var i = 0; i < 4; i++)
        {
            var pdf = new byte[9 * 1024 * 1024];
            Random.Shared.NextBytes(pdf);
            "%PDF-1.7\n"u8.CopyTo(pdf);
            formulaire.Add(new ByteArrayContent(pdf), "fichiers", $"facture-{i}.pdf");
        }

        var reponse = await admin.PostAsync("/api/achats", formulaire);

        Assert.True(reponse.StatusCode == HttpStatusCode.Created, $"{reponse.StatusCode} : {await reponse.Content.ReadAsStringAsync()}");
    }

    // ---- Point 13 : rendez-vous et voiture arrivée ----

    [Fact]
    public async Task La_voiture_arrivee_prend_la_place_de_son_rendez_vous()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var service = await ServiceAsync();
        var telephone = ApiFactory.NumeroAuHasard();
        Guid rdv, autrePlaque;
        await using (var db = baseDeTest.CreerContexte())
        {
            var client = new Client { Telephone = telephone, CreeLe = DateTimeOffset.UtcNow };
            DemandeRdv Rdv(int heure, string plaque) => new()
            {
                Client = client, ServiceId = service, Statut = StatutRdv.Valide, Immatriculation = plaque, CreeLe = DateTimeOffset.UtcNow,
                Debut = HeureTunisie.Le(_jour, new TimeOnly(heure, 0)), Fin = HeureTunisie.Le(_jour, new TimeOnly(heure + 1, 0)),
            };
            var (a, b) = (Rdv(10, "200 TU 1"), Rdv(12, "123TU4567"));
            db.RendezVous.AddRange(a, b);
            await db.SaveChangesAsync();
            (autrePlaque, rdv) = (a.Id, b.Id);
        }

        var premiere = await VoitureAsync(admin, telephone);
        var deuxieme = await VoitureAsync(admin, telephone, plaque: "123 TU 4567");
        await using (var db = baseDeTest.CreerContexte())
        {
            Assert.Equal(rdv, (await db.Passages.AsNoTracking().SingleAsync(p => p.Id == premiere)).RendezVousId);
            Assert.Null((await db.Passages.AsNoTracking().SingleAsync(p => p.Id == deuxieme)).RendezVousId); // déjà arrivé
            Assert.False(await db.Passages.AnyAsync(p => p.RendezVousId == autrePlaque));
        }

        await using (var db = baseDeTest.CreerContexte())
        {
            await db.Passages.Where(p => p.RendezVousId == rdv).ExecuteUpdateAsync(p => p.SetProperty(x => x.RendezVousId, (Guid?)null));
            await db.RendezVous.Where(r => r.ServiceId == service).ExecuteDeleteAsync();
        }
    }

    // ---- Point 14 : session de l'admin ----

    [Fact]
    public async Task Le_jeton_de_l_admin_ne_vaut_qu_un_jour()
    {
        using var factory = new ApiFactory(baseDeTest) { DureesJetonReelles = true };
        static TimeSpan Duree(HttpClient c)
        {
            var jeton = new JsonWebToken(c.DefaultRequestHeaders.Authorization!.Parameter);
            return jeton.ValidTo - jeton.ValidFrom;
        }

        Assert.Equal(TimeSpan.FromDays(1), Duree(await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant)));
        Assert.Equal(TimeSpan.FromDays(7), Duree(await factory.ClientConnecteAsync(ApiFactory.NumeroAuHasard())));
    }
}
