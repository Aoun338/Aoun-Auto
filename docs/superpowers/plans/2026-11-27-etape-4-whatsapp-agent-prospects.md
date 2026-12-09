# Étape 4 — Recevoir et répondre sur WhatsApp, agent pour les prospects : plan d'implémentation

> **Pour les agents :** sous-skill requis : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases à cocher (`- [ ]`).

**Objectif :** les messages WhatsApp des clients arrivent dans l'API (webhook Meta), sont rangés par conversation, et un agent IA répond seul aux questions sur les services, les prix, l'adresse et les horaires ; pour tout le reste il passe la main au gérant, qui répond depuis l'appli.

**Architecture :** webhook Meta dans l'API (vérification + signature HMAC), file en mémoire (`Channel`) traitée par un `BackgroundService` pour répondre 200 tout de suite. Moteur d'agent maison : une boucle « modèle → outils → modèle » derrière une interface `IModeleAgent`, avec trois implémentations : Claude (SDK officiel `Anthropic`, modèle `claude-haiku-5-5`), Ollama (HTTP local, `llama3.1`) et un modèle factice pour les tests. Envoi WhatsApp derrière `IEnvoiWhatsApp` (Meta réel ou simulation). Boîte de réception du gérant dans la PWA (rafraîchie toutes les 5 s ; SignalR plus tard).

**Stack :** .NET 10, `Anthropic` (NuGet), `System.Threading.Channels`, `IHttpClientFactory`, MudBlazor.

**Spec :** document de conception https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW (section « L'agent WhatsApp », plan étape 4), `CLAUDE.md`.

## Contraintes globales

- Tout ce qui précède reste vrai (3 décimales, secrets hors dépôt, paquets `10.*`, rôles, policies côté API).
- **Mode simulation par défaut** (`WhatsApp:Simulation = true`) : aucun message réel n'est envoyé ; le message est enregistré et journalisé.
- L'agent **ne répond qu'avec ce que renvoient ses outils** ; il n'invente aucun prix, horaire ni adresse. Hors sujet → `passer_la_main`.
- Quand le gérant écrit lui-même dans une conversation, l'agent s'y tait jusqu'à ce que le gérant la lui rende.
- Chaque appel d'outil de l'agent est journalisé (`AgentLogs`). L'agent se coupe par `FeatureFlags` (`agent-whatsapp`).
- Réponse libre seulement dans les **24 h** après le dernier message du client (règle Meta) ; au-delà, l'API refuse (`409`) une réponse libre du gérant.
- Clés (`Anthropic:CleApi`, `WhatsApp:Jeton`, `WhatsApp:SecretApp`, `WhatsApp:JetonVerification`) en user-secrets / variables d'environnement uniquement.

## Points de vigilance (testés dans les tâches)

1. **Message reçu deux fois** (Meta renvoie si la réponse tarde) : traité une seule fois (index unique sur l'identifiant Meta) (tâche 3).
2. **Signature absente ou fausse** : `401`, rien n'est enregistré (tâche 3).
3. **Message non texte** (image, audio, position) : enregistré comme « [image] » etc., l'agent passe la main (tâche 4).
4. **Le modèle échoue ou boucle** (erreur réseau, plus de 5 tours d'outils) : le client reçoit « Merci, un conseiller vous répond très vite. » et la conversation passe « à traiter » (tâche 4).
5. **Gérant qui répond après 24 h** : `409` avec un message clair, rien n'est envoyé (tâche 6).

---

### Tâche 1 : Données de la messagerie

**Fichiers :**
- Créer : `src/AounAuto.Domain/Messagerie/Client.cs`, `Conversation.cs`, `MessageWhatsApp.cs`, `StatutConversation.cs`, `JournalAgent.cs` ; `src/AounAuto.Domain/Reglages/FonctionActivable.cs`
- Modifier : `AounAutoDbContext` (+ `DbSet` et configuration), migration `Messagerie`, `DonneesDepart` (drapeau `agent-whatsapp` actif)
- Test : `tests/AounAuto.Tests/Infrastructure/MessagerieDonneesTests.cs`

**Interfaces :**
- Produit :
  - `Client { Guid Id; string Telephone (E.164, unique); string? Nom; DateTimeOffset CreeLe; }`
  - `enum StatutConversation { Agent = 1, ATraiter = 2, Gerant = 3 }`
  - `Conversation { Guid Id; Guid ClientId; Client Client; StatutConversation Statut; DateTimeOffset DernierMessageLe; DateTimeOffset? DernierMessageClientLe; string? RaisonATraiter; }` — une conversation par client.
  - `enum SensMessage { Entrant = 1, Sortant = 2 }`, `enum AuteurMessage { Client = 1, Agent = 2, Gerant = 3 }`
  - `MessageWhatsApp { Guid Id; Guid ConversationId; SensMessage Sens; AuteurMessage Auteur; string Texte; string? IdMeta (unique quand non nul); DateTimeOffset Le; }`
  - `JournalAgent { long Id; Guid ConversationId; string Outil; string Entree; string Sortie; DateTimeOffset Le; }` (table `AgentLogs`)
  - `FonctionActivable { string Cle (clé primaire); bool Active; }` (table `FeatureFlags`), constante `FonctionActivable.AgentWhatsApp = "agent-whatsapp"`.
- [ ] **Étape 1 : tests qui échouent** — `Telephone_client_unique` (deux clients même numéro → `DbUpdateException`) ; `IdMeta_unique` (deux messages même `IdMeta` → `DbUpdateException`) ; `Drapeau_agent_actif_par_defaut`.
- [ ] **Étape 2 : lancer** → échec ; **Étape 3 :** entités, configuration, migration ; **Étape 4 :** PASS ; **Étape 5 : commit** — `Messagerie : clients, conversations, messages, journal de l'agent`

### Tâche 2 : Envoi WhatsApp (Meta ou simulation)

**Fichiers :**
- Créer : `src/AounAuto.Infrastructure/WhatsApp/IEnvoiWhatsApp.cs`, `EnvoiWhatsAppMeta.cs`, `EnvoiWhatsAppSimulation.cs`, `OptionsWhatsApp.cs`
- Test : `tests/AounAuto.Tests/Infrastructure/EnvoiWhatsAppMetaTests.cs`

**Interfaces :**
- Produit :
  - `interface IEnvoiWhatsApp { Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct); }` → identifiant Meta du message (ou `sim-<guid>` en simulation).
  - `OptionsWhatsApp { bool Simulation = true; string? IdNumero; string? Jeton; string? SecretApp; string? JetonVerification; string VersionGraph = "v23.0"; }` (section `WhatsApp`).
  - `EnvoiWhatsAppMeta` : `POST https://graph.facebook.com/{VersionGraph}/{IdNumero}/messages`, en-tête `Authorization: Bearer {Jeton}`, corps `{"messaging_product":"whatsapp","to":"216XXXXXXXX","type":"text","text":{"body":"..."}}` (numéro sans `+`) ; renvoie `messages[0].id` ; erreur HTTP → `ErreurWhatsApp` avec le message de Meta.
  - Enregistrement : simulation si `Simulation` vaut `true` ou si `Jeton`/`IdNumero` manquent.
- [ ] **Étape 1 : tests qui échouent** (`HttpMessageHandler` factice) — `Envoie_le_bon_corps_et_jeton` (URL, en-tête, `to` sans `+`, texte) ; `Renvoie_identifiant_meta` ; `Erreur_meta_levee` (400 avec `{"error":{"message":"x"}}` → `ErreurWhatsApp("x")`).
- [ ] **Étapes 2-4 :** échec → implémentation → PASS ; **Étape 5 : commit** — `Envoi WhatsApp : API Meta et mode simulation`

### Tâche 3 : Webhook Meta (réception)

**Fichiers :**
- Créer : `src/AounAuto.Api/WhatsApp/WebhookEndpoints.cs`, `src/AounAuto.Infrastructure/WhatsApp/ReceptionWhatsApp.cs` (enregistre un message entrant), `src/AounAuto.Infrastructure/WhatsApp/FileMessagesEntrants.cs` (`Channel<Guid>` des conversations à traiter)
- Test : `tests/AounAuto.Tests/Api/WebhookApiTests.cs`

**Interfaces :**
- Produit :
  - `GET /api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=…&hub.challenge=…` → `200` texte `challenge` si le jeton égale `WhatsApp:JetonVerification`, sinon `403`.
  - `POST /api/whatsapp/webhook` : vérifie `X-Hub-Signature-256` (`sha256=` + HMAC-SHA256 hex du corps brut avec `WhatsApp:SecretApp`, comparaison à temps constant) → `401` si faux ; lit `entry[].changes[].value.messages[]` et `contacts[].profile.name` ; ignore les `statuses` ; répond `200` immédiatement.
  - `ReceptionWhatsApp.EnregistrerAsync(string telephoneE164, string? nom, string idMeta, string texte, DateTimeOffset le, CancellationToken ct) → Task<Guid?>` : crée le client et la conversation au besoin, ajoute le message entrant, met à jour `DernierMessageLe`/`DernierMessageClientLe` ; renvoie l'id de conversation, ou `null` si `idMeta` déjà connu.
  - Types non texte → texte `[image]`, `[audio]`, `[document]`, `[position]`, `[autre]`.
- [ ] **Étape 1 : tests qui échouent** — `Verification_jeton_correct_renvoie_challenge`, `Verification_jeton_faux_403`, `Signature_fausse_401_rien_enregistre`, `Message_texte_cree_client_et_conversation` (nom du profil repris), `Meme_message_deux_fois_un_seul_enregistrement`, `Statut_de_livraison_ignore`.
- [ ] **Étapes 2-4 ;** **Étape 5 : commit** — `Webhook WhatsApp : vérification, signature, réception`

### Tâche 4 : Moteur de l'agent

**Fichiers :**
- Créer : `src/AounAuto.Infrastructure/Agent/IModeleAgent.cs` (types d'échange), `OutilsAgent.cs` (`catalogue`, `infos_garage`, `passer_la_main`), `AgentWhatsApp.cs` (boucle et règles), `PromptAgent.cs` (consignes système), `TraitementConversations.cs` (`BackgroundService` qui lit la file)
- Test : `tests/AounAuto.Tests/Agent/AgentWhatsAppTests.cs`, `tests/AounAuto.Tests/Agent/ModeleFactice.cs`

**Interfaces :**
- Produit :
  - `sealed record OutilDefinition(string Nom, string Description, JsonElement SchemaEntree)`
  - `abstract record MessageAgent` : `MessageUtilisateur(string Texte)`, `MessageAssistant(string? Texte, IReadOnlyList<AppelOutil> Appels)`, `ResultatsOutils(IReadOnlyList<ResultatOutil> Resultats)` ; `record AppelOutil(string Id, string Nom, JsonElement Entree)` ; `record ResultatOutil(string IdAppel, string Contenu)`.
  - `interface IModeleAgent { Task<MessageAssistant> RepondreAsync(string consignes, IReadOnlyList<MessageAgent> historique, IReadOnlyList<OutilDefinition> outils, CancellationToken ct); }`
  - `AgentWhatsApp.TraiterAsync(Guid conversationId, CancellationToken ct)` : se tait si statut `Gerant` ou drapeau coupé (statut → `ATraiter`) ; sinon historique = 20 derniers messages ; boucle de 5 tours max ; exécute les outils, journalise chaque appel ; envoie la réponse finale via `IEnvoiWhatsApp` et l'enregistre (`Sortant`, `Agent`) ; en cas d'échec ou de dépassement → message de secours et statut `ATraiter`.
  - Outils : `catalogue` → JSON des services et options actifs (nom, prix TTC, durée, sur devis) ; `infos_garage` → nom, adresse, lien Maps, téléphone, horaires, jours de fermeture ; `passer_la_main { raison }` → statut `ATraiter` + `RaisonATraiter`, renvoie « Dis au client que le gérant va lui répondre. ».
  - Consignes (`PromptAgent`) : français par défaut, répond dans la langue du client (français, derja en lettres latines, arabe) ; réponses courtes adaptées à WhatsApp ; prix en DT avec le nom exact du service ; n'utilise que les outils, n'invente rien ; RDV, réclamation, négociation, question sur une voiture → `passer_la_main` (les outils RDV et voiture arrivent aux étapes 5 et 6).
- [ ] **Étape 1 : tests qui échouent** (modèle factice scripté) — `Repond_avec_le_prix_lu_par_l_outil` (le factice appelle `catalogue`, vérifie que le résultat contient `35.000`, répond ; un message sortant `Agent` est enregistré et « envoyé » en simulation) ; `Prix_modifie_se_voit_dans_l_outil` ; `Se_tait_si_le_gerant_a_repris` ; `Drapeau_coupe_met_a_traiter_sans_repondre` ; `Passer_la_main_met_a_traiter` ; `Echec_du_modele_message_de_secours` ; `Plus_de_5_tours_message_de_secours` ; `Chaque_appel_d_outil_journalise` ; `Message_non_texte_passe_la_main` (le factice est remplacé par la règle : un texte entre crochets seul → passer la main sans appeler le modèle).
- [ ] **Étapes 2-4 ;** **Étape 5 : commit** — `Agent WhatsApp : boucle outils, règles de silence et de secours`

### Tâche 5 : Modèles réels — Claude et Ollama

**Fichiers :**
- Créer : `src/AounAuto.Infrastructure/Agent/ModeleClaude.cs`, `src/AounAuto.Infrastructure/Agent/ModeleOllama.cs`, `src/AounAuto.Infrastructure/Agent/OptionsAgent.cs`
- Test : `tests/AounAuto.Tests/Agent/ModeleOllamaTests.cs`

**Interfaces :**
- `OptionsAgent` (section `Agent`) : `string Modele = "ollama"` (`"claude"` | `"ollama"`), `string ModeleClaude = "claude-haiku-5-5"`, `string ModeleOllama = "llama3.1"`, `string UrlOllama = "http://localhost:11434"`. Clé Claude : `Anthropic:CleApi`.
- `ModeleClaude` : SDK `Anthropic`, `client.Messages.Create` avec `System`, `Tools` (`Tool` + `InputSchema`), `MaxTokens = 1024`, `OutputConfig.Effort = Low` ; conversion des `MessageAgent` en `UserMessageParam` / `AssistantMessageParam` (`TextBlockParam`, `ToolUseBlockParam`) / `ToolResultBlockParam` ; réponse : texte des `TextBlock`, appels des `ToolUseBlock` ; `StopReason == "refusal"` → texte null et aucun appel (l'agent bascule alors en secours).
- `ModeleOllama` : `POST {UrlOllama}/api/chat` `{"model","messages":[{"role":"system"|"user"|"assistant"|"tool",...}],"tools":[{"type":"function","function":{"name","description","parameters"}}],"stream":false}` ; lit `message.content` et `message.tool_calls[].function.{name,arguments}` (identifiants générés `appel-<n>`).
- [ ] **Étape 1 : tests qui échouent** (`HttpMessageHandler` factice) — `Ollama_envoie_outils_et_historique` (rôles, outils au bon format) ; `Ollama_lit_les_appels_d_outils` ; `Ollama_lit_le_texte`.
- [ ] **Étapes 2-4 ;** `ModeleClaude` vérifié par compilation et par le test manuel de la tâche 7.
- [ ] **Étape 5 : commit** — `Agent : modèles Claude Haiku et Ollama`

### Tâche 6 : Boîte de réception du gérant

**Fichiers :**
- Créer : `src/AounAuto.Api/Gerant/ConversationsEndpoints.cs` ; `src/AounAuto.UI/Pages/Conversations.razor`, `src/AounAuto.UI/Pages/ConversationDetail.razor` ; contrats et appels dans `AounAuto.UI/Services`
- Modifier : `Accueil.razor` (tuile « Messages » avec le nombre de conversations à traiter)
- Test : `tests/AounAuto.Tests/Api/ConversationsApiTests.cs`

**Interfaces (policy `Gerant`) :**
- `GET /api/gerant/conversations` → `[{ id, client, telephone, statut, dernierMessage, dernierMessageLe, raisonATraiter }]`, « à traiter » d'abord puis par date décroissante.
- `GET /api/gerant/conversations/{id}` → conversation + 100 derniers messages (`sens`, `auteur`, `texte`, `le`).
- `POST /api/gerant/conversations/{id}/reponse` `{ texte }` → envoie via `IEnvoiWhatsApp`, enregistre (`Sortant`, `Gerant`), statut → `Gerant` ; `409` si `DernierMessageClientLe` est vide ou date de plus de 24 h ; texte vide → `400`.
- `POST /api/gerant/conversations/{id}/rendre-a-l-agent` → statut `Agent`.
- [ ] **Étape 1 : tests qui échouent** — `Liste_a_traiter_d_abord`, `Reponse_du_gerant_envoyee_et_agent_en_pause`, `Reponse_apres_24h_409`, `Rendre_a_l_agent`, `Employe_403`.
- [ ] **Étapes 2-4 ;** écrans : liste avec puce de statut (Agent / À traiter / Gérant), fil de messages en bulles, champ de réponse, bouton « Rendre à l'agent », rafraîchissement toutes les 5 s.
- [ ] **Étape 5 : commit et push** — `Boîte de réception WhatsApp du gérant`

### Tâche 7 : Vérification de bout en bout (avec Oussama)

**Fichiers :** `docs/developpement.md` (section WhatsApp et agent)

- [ ] **Étape 1 (Claude) :** documenter : user-secrets WhatsApp et Anthropic, `Agent:Modele`, URL du webhook à saisir chez Meta (`https://<tunnel>/api/whatsapp/webhook`) et le jeton de vérification, abonnement au champ `messages`.
- [ ] **Étape 2 (Claude) :** test local sans Meta : `POST` d'un faux webhook signé (script `docs/scripts/faux-message.ps1`) → l'agent répond avec Ollama, la réponse apparaît dans la boîte de réception (simulation).
- [ ] **Étape 3 (Oussama) :** tunnel lancé, webhook configuré chez Meta, `WhatsApp:Simulation=false` ; depuis le 53 106 714, « combien coûte un lavage complet ? » → réponse avec le prix de la base ; prix changé dans l'appli → nouveau prix ; une réclamation → l'agent passe la main, la conversation apparaît « à traiter ».
- [ ] **Étape 4 : commit et push** — `Guide : brancher WhatsApp et l'agent`
