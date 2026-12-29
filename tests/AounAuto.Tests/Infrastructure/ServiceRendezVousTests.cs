using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class ServiceRendezVousTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private const string Gerant = "+21622791940";
    private const string Lavage = "Lavage complet (intérieur + extérieur)";

    /// <summary>Mardi 1er décembre 2026, 9 h 10 en Tunisie.</summary>
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 1, 8, 10, 0, TimeSpan.Zero));
    private readonly EnvoiFactice _envoi = new();

    // Chaque test part d'un planning vide.
    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.RendezVous.ExecuteDeleteAsync();
        await db.Passages.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => InitializeAsync();

    private static DateTimeOffset Tunis(int jour, int heure, int minute = 0) => new(2026, 12, jour, heure, minute, 0, TimeSpan.FromHours(1));

    private ServiceRendezVous Service(AounAutoDbContext db, IEnvoiWhatsApp? envoi = null, DbContextOptions<AounAutoDbContext>? options = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Comptes:TelephoneGerant"] = Gerant }).Build();
        var messages = new MessagesClient(baseDeTest.Options, envoi ?? _envoi, _horloge, NullLogger<MessagesClient>.Instance);
        return new ServiceRendezVous(db, options ?? baseDeTest.Options, messages, envoi ?? _envoi, configuration, _horloge, NullLogger<ServiceRendezVous>.Instance);
    }

    private async Task<Guid> NouveauClient(bool fenetreOuverte = true)
    {
        await using var db = baseDeTest.CreerContexte();
        var client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", Nom = "Amira", CreeLe = _horloge.GetUtcNow() };
        var dernier = _horloge.GetUtcNow() - (fenetreOuverte ? TimeSpan.FromMinutes(5) : TimeSpan.FromHours(25));
        db.Conversations.Add(new Conversation { Client = client, DernierMessageLe = dernier, DernierMessageClientLe = dernier });
        await db.SaveChangesAsync();
        return client.Id;
    }

    private async Task<ResultatDemande> Demander(Guid client, DateTimeOffset debut, IEnvoiWhatsApp? envoi = null, string service = Lavage)
    {
        await using var db = baseDeTest.CreerContexte();
        return await Service(db, envoi).DemanderAsync(client, service, debut, CancellationToken.None);
    }

    /// <summary>Voiture à l'atelier sur un poste.</summary>
    private async Task Voiture(TypePoste poste, DateTimeOffset recue, DateTimeOffset finPrevue, EtapePassage etape = EtapePassage.EnCours)
    {
        var client = await NouveauClient();
        await using var db = baseDeTest.CreerContexte();
        db.Passages.Add(new Passage
        {
            ClientId = client, Vehicule = new Vehicule { ClientId = client, Immatriculation = "100 TU 1" }, Travaux = "Travaux",
            Poste = poste, Etape = etape, RecueLe = recue.ToUniversalTime(), FinPrevueLe = finPrevue.ToUniversalTime(),
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Lavage_detailing_et_mecanique_ont_chacun_leur_poste()
    {
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10))).Id);

        Assert.Null((await Demander(await NouveauClient(), Tunis(2, 10))).Id);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10), service: "Nettoyage intérieur approfondi")).Id);
        Assert.Null((await Demander(await NouveauClient(), Tunis(2, 11), service: "Nettoyage intérieur approfondi")).Id);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10), service: "Diagnostic")).Id);
    }

    [Fact]
    public async Task Voiture_a_l_atelier_occupe_son_poste_jusqu_a_sa_fin_prevue()
    {
        await Voiture(TypePoste.Lavage, Tunis(1, 9), Tunis(2, 11));

        Assert.Null((await Demander(await NouveauClient(), Tunis(2, 10, 30))).Id);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10, 30), service: "Diagnostic")).Id);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 11))).Id);
    }

    [Theory]
    [InlineData(EtapePassage.Prete)]
    [InlineData(EtapePassage.Payee)]
    public async Task Voiture_prete_ou_payee_libere_le_poste(EtapePassage etape)
    {
        await Voiture(TypePoste.Lavage, Tunis(1, 9), Tunis(2, 18), etape);

        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10))).Id);
    }

    [Fact]
    public async Task Voiture_en_retard_bloque_le_poste_jusqu_a_la_fin_de_la_journee()
    {
        // Devait finir à 8 h 30, il est 9 h 10 et elle est toujours en cours : on ne sait pas quand le poste sera libre.
        await Voiture(TypePoste.Lavage, Tunis(1, 8), Tunis(1, 8, 30));

        Assert.Null((await Demander(await NouveauClient(), Tunis(1, 16))).Id);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 8))).Id);
    }

    [Fact]
    public async Task Valider_refuse_si_une_voiture_a_pris_le_poste_entre_temps()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;
        await Voiture(TypePoste.Lavage, Tunis(1, 9), Tunis(2, 12));

        await using var db = baseDeTest.CreerContexte();
        var resultat = await Service(db).DeciderAsync(id, true, CancellationToken.None);

        Assert.Equal(EtatDecision.PosteOccupe, resultat.Etat);
        Assert.Empty(_envoi.Envoyes);
        Assert.Equal(StatutRdv.EnAttente, (await Lire(id)).Statut);
        // Le refus reste possible.
        Assert.Equal(EtatDecision.Faite, (await Service(db).DeciderAsync(id, false, CancellationToken.None)).Etat);
    }

    private async Task<DemandeRdv> Lire(Guid id)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.RendezVous.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task Demande_en_attente_et_gerant_alerte_avec_deux_boutons()
    {
        var resultat = await Demander(await NouveauClient(), Tunis(2, 10));

        var rdv = await Lire(resultat.Id!.Value);
        Assert.Equal(StatutRdv.EnAttente, rdv.Statut);
        Assert.Equal(Tunis(2, 11), rdv.Fin);
        Assert.Empty(_envoi.Envoyes); // rien n'est confirmé au client
        var alerte = Assert.Single(_envoi.Boutons);
        Assert.Equal(Gerant, alerte.Telephone);
        Assert.Equal("alerte_rdv_gerant", alerte.Modele);
        Assert.Equal([$"rdv:valider:{rdv.Id}", $"rdv:refuser:{rdv.Id}"], alerte.Charges);
        Assert.Contains("mercredi 02/12 à 10:00", alerte.Parametres);
    }

    [Fact]
    public async Task Dernier_poste_demande_en_meme_temps_un_seul_l_obtient()
    {
        // Un seul poste de lavage : 6 clients le veulent à la même heure.
        var clients = new List<Guid>();
        for (var i = 0; i < 6; i++)
            clients.Add(await NouveauClient());

        var resultats = await Task.WhenAll(clients.Select(c => Demander(c, Tunis(2, 10), new EnvoiFactice())));

        Assert.Single(resultats, r => r.Id is not null);
    }

    [Theory]
    [InlineData(1, 8)]  // passé
    [InlineData(6, 10)] // dimanche
    [InlineData(2, 18)] // fermé
    public async Task Creneau_invalide_jamais_enregistre(int jour, int heure)
    {
        var resultat = await Demander(await NouveauClient(), Tunis(jour, heure));

        Assert.Null(resultat.Id);
        Assert.NotNull(resultat.Erreur);
        Assert.Empty(_envoi.Boutons);
    }

    [Fact]
    public async Task Meme_demande_deux_fois_une_seule_enregistree()
    {
        var client = await NouveauClient();

        var premiere = await Demander(client, Tunis(2, 10));
        var seconde = await Demander(client, Tunis(2, 10));

        Assert.Equal(premiere.Id, seconde.Id);
        Assert.Single(_envoi.Boutons);
    }

    [Fact]
    public async Task Un_client_ne_peut_pas_bloquer_tout_le_planning()
    {
        var client = await NouveauClient();
        for (var heure = 8; heure < 11; heure++)
            Assert.NotNull((await Demander(client, Tunis(2, heure))).Id);

        Assert.Null((await Demander(client, Tunis(2, 14))).Id);
    }

    [Fact]
    public async Task Decisions_simultanees_une_seule_gagne_et_un_seul_message()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;

        async Task<ResultatDecision> Decider(bool valider)
        {
            await using var db = baseDeTest.CreerContexte();
            return await Service(db).DeciderAsync(id, valider, CancellationToken.None);
        }
        var resultats = await Task.WhenAll(Decider(true), Decider(false), Decider(true), Decider(false));

        Assert.Single(resultats, r => r.Etat == EtatDecision.Faite);
        Assert.Single(_envoi.Envoyes);
    }

    [Fact]
    public async Task Valider_confirme_au_client()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;

        await using var db = baseDeTest.CreerContexte();
        var resultat = await Service(db).DeciderAsync(id, true, CancellationToken.None);

        Assert.Equal("texte", resultat.EnvoiClient);
        Assert.Contains("confirmé", Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutRdv.Valide, (await Lire(id)).Statut);
    }

    [Fact]
    public async Task Valider_hors_24h_utilise_le_modele()
    {
        var id = (await Demander(await NouveauClient(fenetreOuverte: false), Tunis(2, 10))).Id!.Value;

        await using var db = baseDeTest.CreerContexte();
        await Service(db).DeciderAsync(id, true, CancellationToken.None);

        Assert.Equal("rdv_confirme", Assert.Single(_envoi.Modeles).Modele);
        Assert.Empty(_envoi.Envoyes);
    }

    [Fact]
    public async Task Refuser_libere_le_poste_et_annonce_un_rappel()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;

        await using var db = baseDeTest.CreerContexte();
        await Service(db).DeciderAsync(id, false, CancellationToken.None);

        Assert.Equal(StatutRdv.ARappeler, (await Lire(id)).Statut);
        var texte = Assert.Single(_envoi.Envoyes).Texte;
        Assert.Contains("appeler", texte);
        Assert.DoesNotContain("confirmé", texte);
        Assert.NotNull((await Demander(await NouveauClient(), Tunis(2, 10))).Id);
    }

    [Fact]
    public async Task Creneau_passe_ne_peut_plus_etre_valide()
    {
        var id = (await Demander(await NouveauClient(), Tunis(1, 12))).Id!.Value;
        _horloge.Advance(TimeSpan.FromHours(4));

        await using var db = baseDeTest.CreerContexte();
        var resultat = await Service(db).DeciderAsync(id, true, CancellationToken.None);

        Assert.Equal(EtatDecision.CreneauPasse, resultat.Etat);
        Assert.Empty(_envoi.Envoyes);
        Assert.Equal(StatutRdv.EnAttente, (await Lire(id)).Statut);
    }

    [Fact]
    public async Task Relance_apres_le_delai_seulement_et_pas_apres_decision()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;

        async Task Relancer()
        {
            await using var db = baseDeTest.CreerContexte();
            await Service(db).RelancerAsync(CancellationToken.None);
        }
        _horloge.Advance(TimeSpan.FromMinutes(59));
        await Relancer();
        Assert.Single(_envoi.Boutons);

        _horloge.Advance(TimeSpan.FromMinutes(1));
        await Task.WhenAll(Relancer(), Relancer()); // deux tâches en même temps : une seule relance
        Assert.Equal(2, _envoi.Boutons.Count);

        await using (var db = baseDeTest.CreerContexte())
            await Service(db).DeciderAsync(id, true, CancellationToken.None);
        _horloge.Advance(TimeSpan.FromMinutes(61));
        await Relancer();
        Assert.Equal(2, _envoi.Boutons.Count);
    }

    [Theory]
    [InlineData(true, StatutRdv.Valide)]
    [InlineData(false, StatutRdv.EnAttente)]
    public async Task Absence_de_l_admin_accepte_sans_reponse_seulement_s_il_l_a_choisi(bool accepter, StatutRdv attendu)
    {
        var jour = HeureTunisie.Jour(_horloge.GetUtcNow());
        var remplacant = new AounAuto.Infrastructure.Comptes.Utilisateur { Id = Guid.NewGuid(), UserName = $"+2165{Random.Shared.Next(1000000, 9999999)}", NomAffiche = "Leila" };
        var absence = AounAuto.Domain.Travail.AbsenceAdmin.Creer(jour, jour.AddDays(1), remplacant.Id, accepter, jour);
        await using (var db = baseDeTest.CreerContexte())
        {
            db.Users.Add(remplacant);
            db.AbsencesAdmin.Add(absence);
            await db.SaveChangesAsync();
        }
        try
        {
            var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;
            Assert.Contains(_envoi.Boutons, b => b.Telephone == remplacant.UserName);

            _horloge.Advance(TimeSpan.FromMinutes(59));
            await using (var db = baseDeTest.CreerContexte())
                await Service(db).RelancerAsync(CancellationToken.None);
            Assert.Equal(StatutRdv.EnAttente, (await Lire(id)).Statut);

            _horloge.Advance(TimeSpan.FromMinutes(2));
            await using (var db = baseDeTest.CreerContexte())
                await Service(db).RelancerAsync(CancellationToken.None);
            Assert.Equal(attendu, (await Lire(id)).Statut);
        }
        finally
        {
            await using var db = baseDeTest.CreerContexte();
            await db.AbsencesAdmin.Where(x => x.Id == absence.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Alerte_en_echec_demande_gardee_puis_relancee()
    {
        var resultat = await Demander(await NouveauClient(), Tunis(2, 10), new EnvoiEnPanne());
        Assert.Equal(StatutRdv.EnAttente, (await Lire(resultat.Id!.Value)).Statut);

        // L'alerte n'est jamais partie : nouvel essai après 5 minutes, sans attendre le délai complet.
        _horloge.Advance(TimeSpan.FromMinutes(5));
        await using var db = baseDeTest.CreerContexte();
        await Service(db).RelancerAsync(CancellationToken.None);

        Assert.Single(_envoi.Boutons);
    }

    [Fact]
    public async Task Creneau_laisse_toujours_le_temps_d_une_relance()
    {
        // 9 h 10, relance après 60 min : le premier créneau doit laisser 2 h au gérant.
        await using (var db = baseDeTest.CreerContexte())
            Assert.Equal(Tunis(1, 11, 30), (await Service(db).ProposerAsync(Lavage, null, CancellationToken.None)).Creneaux[0]);
        Assert.Null((await Demander(await NouveauClient(), Tunis(1, 10))).Id);
    }

    [Fact]
    public async Task Demande_repetee_apres_validation_ne_prend_pas_un_autre_poste()
    {
        var client = await NouveauClient();
        var id = (await Demander(client, Tunis(2, 10))).Id!.Value;
        await using (var db = baseDeTest.CreerContexte())
            await Service(db).DeciderAsync(id, true, CancellationToken.None);

        var repetee = await Demander(client, Tunis(2, 10));

        Assert.Equal(id, repetee.Id);
        Assert.Equal(StatutRdv.Valide, repetee.Statut);
        Assert.Single(_envoi.Boutons);
    }

    /// <summary>Fait échouer l'enregistrement d'une demande, comme une panne de la base.</summary>
    private sealed class PanneEnregistrement : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new TimeoutException("base indisponible");
    }

    [Fact]
    public async Task Enregistrement_en_panne_jamais_rejoue_par_le_contexte_de_l_agent()
    {
        var client = await NouveauClient();
        var enPanne = new DbContextOptionsBuilder<AounAutoDbContext>(baseDeTest.Options).AddInterceptors(new PanneEnregistrement()).Options;
        await using var contexteAgent = baseDeTest.CreerContexte();

        await Assert.ThrowsAsync<TimeoutException>(() =>
            Service(contexteAgent, options: enPanne).DemanderAsync(client, Lavage, Tunis(2, 10), CancellationToken.None));
        await contexteAgent.SaveChangesAsync(); // ce que fait l'agent pour enregistrer son message de secours

        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.RendezVous.AnyAsync(r => r.ClientId == client));
    }

    /// <summary>Le téléphone du gérant coupe la connexion au moment de l'envoi.</summary>
    private sealed class CoupureAvantEnvoi(EnvoiFactice vrai, CancellationTokenSource coupure) : IEnvoiWhatsApp
    {
        public async Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct)
        {
            await coupure.CancelAsync();
            ct.ThrowIfCancellationRequested();
            return await vrai.EnvoyerTexteAsync(telephoneE164, texte, ct);
        }

        public Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
            CancellationToken ct) => vrai.EnvoyerModeleAsync(telephoneE164, modele, langue, parametres, ct);

        public Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
            IReadOnlyList<string> charges, CancellationToken ct) =>
            vrai.EnvoyerModeleAvecBoutonsAsync(telephoneE164, modele, langue, parametres, charges, ct);

        public Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct) =>
            vrai.EnvoyerCodeConnexionAsync(telephoneE164, modele, langue, code, ct);
    }

    [Fact]
    public async Task Connexion_coupee_apres_la_decision_le_client_est_quand_meme_prevenu()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;
        using var coupure = new CancellationTokenSource();

        await using var db = baseDeTest.CreerContexte();
        await Service(db, new CoupureAvantEnvoi(_envoi, coupure)).DeciderAsync(id, true, coupure.Token);

        Assert.Single(_envoi.Envoyes);
        Assert.Equal("texte", (await Lire(id)).NotificationClient);
    }

    [Fact]
    public async Task Message_en_echec_visible_puis_renvoye_une_seule_fois()
    {
        var id = (await Demander(await NouveauClient(), Tunis(2, 10))).Id!.Value;
        await using (var db = baseDeTest.CreerContexte())
            await Service(db, new EnvoiEnPanne()).DeciderAsync(id, true, CancellationToken.None);
        Assert.True(ServiceRendezVous.ARenvoyer(await Lire(id), _horloge.GetUtcNow()));

        async Task<string?> Renvoyer()
        {
            await using var db = baseDeTest.CreerContexte();
            return await Service(db).RenvoyerNotificationAsync(id, CancellationToken.None);
        }
        var resultats = await Task.WhenAll(Renvoyer(), Renvoyer(), Renvoyer());

        Assert.Single(resultats, r => r == "texte");
        Assert.Single(_envoi.Envoyes);
        Assert.False(ServiceRendezVous.ARenvoyer(await Lire(id), _horloge.GetUtcNow()));
    }

    [Theory]
    [InlineData("Lavage simple exterieur", "Lavage simple extérieur")]
    [InlineData("LAVAGE SIMPLE EXTÉRIEUR", "Lavage simple extérieur")]
    [InlineData("simple lavage", "Lavage simple extérieur")]
    [InlineData("polissage complet", "Polissage complet (correction multi-étapes + protection)")]
    public async Task Service_trouve_sans_accents_ni_majuscules(string saisi, string attendu)
    {
        await using var db = baseDeTest.CreerContexte();

        Assert.Equal(attendu, (await Service(db).ProposerAsync(saisi, null, CancellationToken.None)).Service);
    }

    [Fact]
    public async Task Service_inconnu_renvoie_les_vrais_noms()
    {
        await using var db = baseDeTest.CreerContexte();

        var resultat = await Service(db).ProposerAsync("Peinture", null, CancellationToken.None);

        Assert.Contains("Lavage simple extérieur", resultat.Erreur);
    }

    [Fact]
    public async Task Service_inconnu_ou_ambigu_refuse()
    {
        await using var db = baseDeTest.CreerContexte();
        var service = Service(db);

        Assert.NotNull((await service.ProposerAsync("Peinture complète", null, CancellationToken.None)).Erreur);
        Assert.NotNull((await service.ProposerAsync("Lavage", null, CancellationToken.None)).Erreur);
        Assert.Equal(3, (await service.ProposerAsync("lavage complet", null, CancellationToken.None)).Creneaux.Count);
    }
}
