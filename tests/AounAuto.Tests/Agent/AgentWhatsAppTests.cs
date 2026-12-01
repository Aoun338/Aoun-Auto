using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AounAuto.Tests.Agent;

[Collection("Base")]
public class AgentWhatsAppTests(BaseDeTestFixture baseDeTest)
{
    private readonly EnvoiFactice _envoi = new();

    /// <summary>Crée un client avec un message entrant ; renvoie l'id de la conversation.</summary>
    private async Task<Guid> ConversationAvecMessage(string texte, StatutConversation statut = StatutConversation.Agent)
    {
        await using var db = baseDeTest.CreerContexte();
        var maintenant = DateTimeOffset.UtcNow;
        var client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", Nom = "Test", CreeLe = maintenant };
        var conversation = new Conversation { Client = client, Statut = statut, DernierMessageLe = maintenant, DernierMessageClientLe = maintenant };
        db.Conversations.Add(conversation);
        db.Messages.Add(new MessageWhatsApp
        {
            ConversationId = conversation.Id, Sens = SensMessage.Entrant, Auteur = AuteurMessage.Client,
            Texte = texte, IdMeta = $"wamid.{Guid.NewGuid():N}", Le = maintenant, RecuLe = maintenant,
        });
        await db.SaveChangesAsync();
        return conversation.Id;
    }

    // ---- Étape 5 : « où en est ma voiture ? » ----

    /// <summary>Ajoute une voiture au garage pour le client de la conversation (ou pour un autre client si demandé).</summary>
    private async Task AjouterPassage(Guid conversationId, string immatriculation, EtapePassage etape, decimal? montant, bool autreClient = false)
    {
        await using var db = baseDeTest.CreerContexte();
        var clientId = autreClient
            ? (await db.Clients.AddAsync(new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", CreeLe = DateTimeOffset.UtcNow })).Entity.Id
            : (await db.Conversations.SingleAsync(c => c.Id == conversationId)).ClientId;
        var vehicule = new Vehicule { ClientId = clientId, Immatriculation = immatriculation, Modele = "Clio" };
        db.Passages.Add(new Passage
        {
            ClientId = clientId, Vehicule = vehicule, Travaux = "Lavage complet", Etape = etape, MontantTtc = montant, RecueLe = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private async Task<string?> ResultatMaVoiture(Guid id)
    {
        string? resultat = null;
        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("ma_voiture"),
            h => { resultat = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("Voilà."); }));
        return resultat;
    }

    [Fact]
    public async Task Ma_voiture_donne_etape_et_montant()
    {
        var id = await ConversationAvecMessage("Où en est ma voiture ?");
        await AjouterPassage(id, "111 TU 1111", EtapePassage.EnCours, 60m);

        var resultat = await ResultatMaVoiture(id);

        Assert.Contains("111 TU 1111", resultat);
        Assert.Contains("en cours", resultat);
        Assert.Contains("60.000", resultat);
    }

    [Fact]
    public async Task Ma_voiture_deux_voitures()
    {
        var id = await ConversationAvecMessage("Mes voitures ?");
        await AjouterPassage(id, "222 TU 2222", EtapePassage.Recue, null);
        await AjouterPassage(id, "333 TU 3333", EtapePassage.Prete, 120m);

        var resultat = await ResultatMaVoiture(id);

        Assert.Contains("222 TU 2222", resultat);
        Assert.Contains("333 TU 3333", resultat);
        Assert.Contains("pas encore fixé", resultat);
    }

    [Fact]
    public async Task Ma_voiture_jamais_celle_d_un_autre()
    {
        var id = await ConversationAvecMessage("Ma voiture ?");
        await AjouterPassage(id, "999 TU 9999", EtapePassage.EnCours, 80m, autreClient: true);

        var resultat = await ResultatMaVoiture(id);

        Assert.DoesNotContain("999 TU 9999", resultat);
        Assert.Contains("aucune", resultat, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Montant_du_passage_accepte_par_le_garde_fou()
    {
        var id = await ConversationAvecMessage("Combien je dois ?");
        await AjouterPassage(id, "444 TU 4444", EtapePassage.Prete, 47.5m);

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("ma_voiture"),
            _ => ModeleFactice.Texte("Votre voiture est prête : 47,500 DT.")));

        Assert.Equal("Votre voiture est prête : 47,500 DT.", Assert.Single(_envoi.Envoyes).Texte);
    }

    [Fact]
    public async Task Montant_d_un_autre_client_bloque()
    {
        var id = await ConversationAvecMessage("Combien je dois ?");
        await AjouterPassage(id, "555 TU 5555", EtapePassage.Prete, 51m, autreClient: true);

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("ma_voiture"),
            _ => ModeleFactice.Texte("Vous devez 51 DT.")));

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
    }

    // ---- Étape 6 : rendez-vous ----

    [Fact]
    public async Task Rendez_vous_demande_jamais_annonce_comme_confirme()
    {
        var id = await ConversationAvecMessage("Je veux un lavage complet demain");
        string? debut = null;
        // Le modèle prend le premier créneau proposé, puis prétend à tort que c'est confirmé.
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("creneaux_libres", new { service = "Lavage complet" }),
            h =>
            {
                debut = JsonDocument.Parse(ModeleFactice.DernierResultat(h)).RootElement
                    .GetProperty("creneaux")[0].GetProperty("debut").GetString();
                return ModeleFactice.Outil("demander_rdv", new { service = "Lavage complet", debut });
            },
            _ => ModeleFactice.Texte("C'est confirmé, à demain !"));

        await Traiter(id, modele);

        var texte = Assert.Single(_envoi.Envoyes).Texte;
        Assert.DoesNotContain("C'est confirmé", texte);
        Assert.Contains("demande", texte);
        await using var db = baseDeTest.CreerContexte();
        var clientId = (await db.Conversations.SingleAsync(c => c.Id == id)).ClientId;
        var rdv = await db.RendezVous.SingleAsync(r => r.ClientId == clientId);
        Assert.Equal(StatutRdv.EnAttente, rdv.Statut);
        Assert.Equal(debut, HeureTunisie.De(rdv.Debut).ToString("yyyy-MM-dd'T'HH:mm"));
        await db.RendezVous.Where(r => r.ClientId == clientId).ExecuteDeleteAsync();
    }

    [Theory]
    [InlineData("Votre rendez-vous est confirmé pour demain à 10 h.")]
    [InlineData("Votre RDV a bien été réservé.")]
    [InlineData("C'est confirmé, à demain !")]
    public async Task Confirmation_inventee_bloquee(string reponse)
    {
        var id = await ConversationAvecMessage("Demain 10 h ?");

        await Traiter(id, new ModeleFactice(_ => ModeleFactice.Texte(reponse)));

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Theory]
    [InlineData("hier matin")]
    [InlineData("2020-01-01T10:00")]
    [InlineData("2020-01-01 10:00")]
    public async Task Date_illisible_ou_passee_refusee(string debut)
    {
        var id = await ConversationAvecMessage("Un rendez-vous ?");
        string? resultat = null;

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("demander_rdv", new { service = "Lavage complet", debut }),
            h => { resultat = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("Quel autre jour vous convient ?"); }));

        Assert.Contains("erreur", resultat);
        Assert.Equal("Quel autre jour vous convient ?", Assert.Single(_envoi.Envoyes).Texte);
    }

    [Fact]
    public async Task Mauvaise_annee_l_outil_rend_la_date_du_jour_et_de_vrais_creneaux()
    {
        // Vu en vrai avec Ollama : le modèle a demandé décembre 2024 au lieu de décembre 2026.
        var id = await ConversationAvecMessage("Demain 8 h");
        string? resultat = null;

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("demander_rdv", new { service = "Lavage complet", debut = "2024-12-02T08:00" }),
            h => { resultat = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("Voici d'autres créneaux."); }));

        var json = JsonDocument.Parse(resultat!).RootElement;
        Assert.Equal(HeureTunisie.De(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd"), json.GetProperty("dateDuJour").GetString());
        Assert.Equal(3, json.GetProperty("creneaux").GetArrayLength());
    }

    // ---- Corrections après relecture ----

    [Fact]
    public async Task Delai_depasse_du_modele_message_de_secours()
    {
        var id = await ConversationAvecMessage("Bonjour");
        var modele = new ModeleFactice(_ => throw new TaskCanceledException("délai dépassé"));

        await Traiter(id, modele);

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Deuxieme_message_rapide_recoit_une_reponse()
    {
        // Le client envoie m1 puis m2 pendant que l'agent répond à m1 : la réponse est enregistrée après m2.
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-1);
        Guid id;
        await using (var db = baseDeTest.CreerContexte())
        {
            var conversation = new Conversation
            {
                Client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", CreeLe = t0 },
                DernierMessageLe = t0, DernierMessageClientLe = t0, DernierEntrantTraiteLe = t0,
            };
            db.Conversations.Add(conversation);
            db.Messages.AddRange(
                new MessageWhatsApp { ConversationId = conversation.Id, Sens = SensMessage.Entrant, Auteur = AuteurMessage.Client, Texte = "Bonjour", Le = t0, RecuLe = t0 },
                new MessageWhatsApp { ConversationId = conversation.Id, Sens = SensMessage.Entrant, Auteur = AuteurMessage.Client, Texte = "Combien le lavage ?", Le = t0.AddSeconds(5), RecuLe = t0.AddSeconds(5) },
                new MessageWhatsApp { ConversationId = conversation.Id, Sens = SensMessage.Sortant, Auteur = AuteurMessage.Agent, Texte = "Bonjour !", Le = t0.AddSeconds(9), RecuLe = t0.AddSeconds(9) });
            await db.SaveChangesAsync();
            id = conversation.Id;
        }
        var modele = new ModeleFactice(_ => ModeleFactice.Texte("Quel lavage souhaitez-vous ?"));

        await Traiter(id, modele);

        Assert.Equal(1, modele.Appels);
        Assert.Single(_envoi.Envoyes);
    }

    [Fact]
    public async Task Message_deja_traite_pas_de_double_reponse()
    {
        var id = await ConversationAvecMessage("Bonjour");
        await Traiter(id, new ModeleFactice(_ => ModeleFactice.Texte("Bonjour !")));
        var second = new ModeleFactice(_ => ModeleFactice.Texte("doublon"));

        await Traiter(id, second);

        Assert.Equal(0, second.Appels);
        Assert.Single(_envoi.Envoyes);
    }

    [Theory]
    [InlineData("Le lavage coûte 37 دينار")]
    [InlineData("Le lavage coûte 37 D.T")]
    [InlineData("Le lavage coûte DT 37")]
    [InlineData("Le lavage coûte TND 37")]
    [InlineData("Le lavage coûte 37dt")]
    public async Task Prix_invente_bloque_tous_formats(string reponse)
    {
        var id = await ConversationAvecMessage("Prix ?");

        await Traiter(id, new ModeleFactice(_ => ModeleFactice.Texte(reponse)));

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
    }

    [Fact]
    public async Task Raison_trop_longue_coupee()
    {
        var id = await ConversationAvecMessage("Réclamation…");
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("passer_la_main", new { raison = new string('x', 900) }),
            _ => ModeleFactice.Texte("Le gérant vous répond très vite."));

        await Traiter(id, modele);

        var conversation = await Recharger(id);
        Assert.Equal(StatutConversation.ATraiter, conversation.Statut);
        Assert.Equal(500, conversation.RaisonATraiter!.Length);
        Assert.Single(_envoi.Envoyes);
    }

    private async Task Traiter(Guid conversationId, IModeleAgent modele)
    {
        await using var db = baseDeTest.CreerContexte();
        var messages = new MessagesClient(db, _envoi, TimeProvider.System, NullLogger<MessagesClient>.Instance);
        var rendezVous = new ServiceRendezVous(db, messages, _envoi, new ConfigurationBuilder().Build(), TimeProvider.System,
            NullLogger<ServiceRendezVous>.Instance);
        var agent = new AgentWhatsApp(db, modele, new OutilsAgent(db, rendezVous), _envoi, TimeProvider.System, NullLogger<AgentWhatsApp>.Instance);
        await agent.TraiterAsync(conversationId, CancellationToken.None);
    }

    private async Task<Conversation> Recharger(Guid id)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.Conversations.SingleAsync(c => c.Id == id);
    }

    [Fact]
    public async Task Repond_avec_le_prix_lu_par_l_outil()
    {
        var id = await ConversationAvecMessage("Combien coûte le lavage complet ?");
        string? resultatOutil = null;
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("catalogue"),
            h => { resultatOutil = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("Le lavage complet coûte 35 DT."); });

        await Traiter(id, modele);

        Assert.Contains("Lavage complet (intérieur + extérieur)", resultatOutil);
        Assert.Contains("35.000", resultatOutil);
        Assert.Equal("Le lavage complet coûte 35 DT.", Assert.Single(_envoi.Envoyes).Texte);
        await using var db = baseDeTest.CreerContexte();
        var sortant = await db.Messages.SingleAsync(m => m.ConversationId == id && m.Sens == SensMessage.Sortant);
        Assert.Equal(AuteurMessage.Agent, sortant.Auteur);
        Assert.Equal("Le lavage complet coûte 35 DT.", sortant.Texte);
    }

    [Fact]
    public async Task Prix_invente_bloque_et_passe_la_main()
    {
        var id = await ConversationAvecMessage("C'est combien le polissage complet ?");
        var modele = new ModeleFactice(_ => ModeleFactice.Texte("Le polissage complet coûte 42 DT."));

        await Traiter(id, modele);

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        var conversation = await Recharger(id);
        Assert.Equal(StatutConversation.ATraiter, conversation.Statut);
        Assert.Contains("42", conversation.RaisonATraiter);
    }

    [Theory]
    [InlineData("Le polissage complet coûte 500 DT.")]
    [InlineData("Polissage complet : 500,000 DT, désodorisation 10 dinars.")]
    [InlineData("Lavage simple 20.000 TND")]
    public async Task Prix_du_catalogue_accepte(string reponse)
    {
        var id = await ConversationAvecMessage("Vos prix ?");
        var modele = new ModeleFactice(_ => ModeleFactice.Outil("catalogue"), _ => ModeleFactice.Texte(reponse));

        await Traiter(id, modele);

        Assert.Equal(reponse, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.Agent, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Prix_d_une_option_donne_pour_un_lavage_bloque()
    {
        // Vu en vrai avec Ollama : 15 DT existe au catalogue, mais c'est le prix du nettoyage de siège bébé.
        var id = await ConversationAvecMessage("Un lavage simple ?");

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Outil("catalogue"),
            _ => ModeleFactice.Texte("Le lavage simple extérieur coûte 15 DT et prend environ 15 minutes.")));

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Le_modele_peut_corriger_une_fois_son_prix()
    {
        var id = await ConversationAvecMessage("Un lavage simple ?");

        await Traiter(id, new ModeleFactice(
            _ => ModeleFactice.Texte("Le lavage simple extérieur coûte 15 DT."),
            _ => ModeleFactice.Outil("catalogue"),
            _ => ModeleFactice.Texte("Lavage simple extérieur : 20 DT")));

        Assert.Equal("Lavage simple extérieur : 20 DT", Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.Agent, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Prix_modifie_se_voit_dans_l_outil()
    {
        var id = await ConversationAvecMessage("Prix lavage complet ?");
        await using var db = baseDeTest.CreerContexte();
        await db.Services.Where(s => s.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(x => x.PrixTtc, 41.250m));
        try
        {
            string? resultatOutil = null;
            var modele = new ModeleFactice(
                _ => ModeleFactice.Outil("catalogue"),
                h => { resultatOutil = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("41,250 DT"); });

            await Traiter(id, modele);

            Assert.Contains("41.250", resultatOutil);
        }
        finally
        {
            await db.Services.Where(s => s.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(x => x.PrixTtc, 35.000m));
        }
    }

    [Fact]
    public async Task Infos_garage_donne_adresse_et_horaires()
    {
        var id = await ConversationAvecMessage("Vous êtes où ?");
        string? resultatOutil = null;
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("infos_garage"),
            h => { resultatOutil = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("Adresse…"); });

        await Traiter(id, modele);

        Assert.Contains("08:00", resultatOutil);
        Assert.Contains("Dimanche", resultatOutil);
        Assert.DoesNotContain("TauxTva", resultatOutil, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Infos_manquantes_signalees_sans_valeur_bidon()
    {
        // Données de départ : adresse « À compléter », pas de téléphone ni de lien Maps.
        var id = await ConversationAvecMessage("Votre adresse ?");
        string? resultatOutil = null;
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("infos_garage"),
            h => { resultatOutil = ModeleFactice.DernierResultat(h); return ModeleFactice.Texte("…"); });

        await Traiter(id, modele);

        Assert.DoesNotContain("À compléter", resultatOutil);
        Assert.Contains("nonRenseigne", resultatOutil);
        Assert.Contains("adresse", resultatOutil);
        Assert.DoesNotContain("\"telephone\":null", resultatOutil);
    }

    [Fact]
    public async Task Se_tait_si_le_gerant_a_repris()
    {
        var id = await ConversationAvecMessage("Merci", StatutConversation.Gerant);
        var modele = new ModeleFactice(_ => ModeleFactice.Texte("ne doit pas partir"));

        await Traiter(id, modele);

        Assert.Equal(0, modele.Appels);
        Assert.Empty(_envoi.Envoyes);
        Assert.Equal(StatutConversation.Gerant, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Drapeau_coupe_met_a_traiter_sans_repondre()
    {
        var id = await ConversationAvecMessage("Bonjour");
        await using var db = baseDeTest.CreerContexte();
        await db.FonctionsActivables.Where(f => f.Cle == FonctionActivable.AgentWhatsApp).ExecuteUpdateAsync(f => f.SetProperty(x => x.Active, false));
        try
        {
            var modele = new ModeleFactice(_ => ModeleFactice.Texte("ne doit pas partir"));

            await Traiter(id, modele);

            Assert.Equal(0, modele.Appels);
            Assert.Empty(_envoi.Envoyes);
            Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
        }
        finally
        {
            await db.FonctionsActivables.Where(f => f.Cle == FonctionActivable.AgentWhatsApp).ExecuteUpdateAsync(f => f.SetProperty(x => x.Active, true));
        }
    }

    [Fact]
    public async Task Passer_la_main_met_a_traiter()
    {
        var id = await ConversationAvecMessage("Ma voiture est rayée après votre lavage !");
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("passer_la_main", new { raison = "réclamation" }),
            _ => ModeleFactice.Texte("Je transmets au gérant, il vous répond très vite."));

        await Traiter(id, modele);

        var conversation = await Recharger(id);
        Assert.Equal(StatutConversation.ATraiter, conversation.Statut);
        Assert.Equal("réclamation", conversation.RaisonATraiter);
        Assert.Single(_envoi.Envoyes);
    }

    [Fact]
    public async Task Echec_du_modele_message_de_secours()
    {
        var id = await ConversationAvecMessage("Bonjour");
        var modele = new ModeleFactice(_ => throw new HttpRequestException("réseau coupé"));

        await Traiter(id, modele);

        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Plus_de_5_tours_message_de_secours()
    {
        var id = await ConversationAvecMessage("Bonjour");
        var modele = new ModeleFactice(_ => ModeleFactice.Outil("catalogue"));

        await Traiter(id, modele);

        Assert.Equal(5, modele.Appels);
        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Chaque_appel_d_outil_journalise()
    {
        var id = await ConversationAvecMessage("Prix ?");
        var modele = new ModeleFactice(
            _ => ModeleFactice.Outil("catalogue"),
            _ => ModeleFactice.Outil("infos_garage"),
            _ => ModeleFactice.Texte("Voilà."));

        await Traiter(id, modele);

        await using var db = baseDeTest.CreerContexte();
        var outils = await db.JournalAgent.Where(j => j.ConversationId == id).OrderBy(j => j.Id).Select(j => j.Outil).ToListAsync();
        Assert.Equal(["catalogue", "infos_garage"], outils);
    }

    [Fact]
    public async Task Message_non_texte_passe_la_main()
    {
        var id = await ConversationAvecMessage("[image]");
        var modele = new ModeleFactice(_ => ModeleFactice.Texte("ne doit pas partir"));

        await Traiter(id, modele);

        Assert.Equal(0, modele.Appels);
        Assert.Equal(AgentWhatsApp.MessageSecours, Assert.Single(_envoi.Envoyes).Texte);
        Assert.Equal(StatutConversation.ATraiter, (await Recharger(id)).Statut);
    }

    [Fact]
    public async Task Historique_commence_par_le_client()
    {
        var id = await ConversationAvecMessage("Bonjour");
        var modele = new ModeleFactice(_ => ModeleFactice.Texte("Bonjour !"));

        await Traiter(id, modele);

        var historique = Assert.Single(modele.Historiques);
        Assert.IsType<MessageUtilisateur>(historique[0]);
        Assert.Contains(modele.Outils!, o => o.Nom == "catalogue");
        Assert.Contains(modele.Outils!, o => o.Nom == "passer_la_main");
    }
}
