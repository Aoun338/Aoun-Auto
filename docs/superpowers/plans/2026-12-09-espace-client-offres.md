# Espace client et offres — plan de réalisation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** inscription ouverte des clients (code WhatsApp), système d'offres (déclencheur + cadeau + limites) avec bons, utilisation au comptoir, espace client sur téléphone, page Offres de l'admin, envoi WhatsApp des promos et de l'anniversaire.

**Architecture :** règles pures des offres dans `AounAuto.Domain/Offres` (sans base, testées en unitaire). `ServiceOffres` (Infrastructure) crée, retire et utilise les bons ; il est appelé par l'atelier au passage à « payée », à l'annulation et à la correction. Les avantages `PremierPassage` et `Campagne` se calculent à la lecture ; les autres sont des lignes `Bon`. Espace client sous `/api/client` (politique `Client`), filtré par le numéro du jeton.

**Tech Stack :** .NET 10, ASP.NET Core minimal API, EF Core + Npgsql, Identity + JWT, Hangfire, Blazor WASM + MudBlazor, xUnit + Testcontainers.

**Spec :** `docs/superpowers/specs/2026-12-09-espace-client-offres-design.md`

## Global Constraints

- Français partout (code métier, messages, interface). Montants TTC en DT, `decimal(10,3)`, arrondi 3 décimales `MidpointRounding.AwayFromZero`.
- Jour et mois = heure de Tunis (`HeureTunisie`). Heure : `TimeProvider` injecté.
- Un lavage = passage au poste `TypePoste.Lavage` ; un detailing = poste `TypePoste.Detailing`.
- **Les offres se cumulent** : un passage payé avec remise compte et déclenche ; un passage payé **0 DT** ne compte jamais et ne déclenche rien.
- **Un seul avantage par passage.** `Campagne` et `PremierPassage` : une fois par client et par offre.
- Code de connexion **par WhatsApp** (modèle `code_connexion`), inscription ouverte à tout numéro tunisien valide.
- Promo et anniversaire : modèles marketing `offre_promo` et `anniversaire`, seulement aux clients `AccepteOffres = true`, une fois par client et par campagne/année. Jamais d'envoi réel dans les tests (`EnvoiFactice`, `WhatsApp:Simulation`).
- Règles d'accès dans l'API : routes `/api/client/...` filtrées par le client du jeton ; routes `/api/gerant/offres` politique `Gerant`.
- Le modèle `voiture_prete` ne change pas (3 paramètres) ; le nom de l'avantage n'apparaît que dans le texte libre.
- Commits fréquents sur `espace-client`, message en français + `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Tests : `dotnet test` (Docker démarré). Migration : `dotnet ef migrations add <Nom> -p src/AounAuto.Infrastructure -s src/AounAuto.Api`.

## Review Focus

1. **Client A lit les données de client B** (id de passage ou de bon d'un autre dans l'URL) : 404, rien révélé → test `Client_ne_voit_pas_un_autre_client` (tâche 6).
2. **Double clic sur « Utiliser »** ou deux bons sur le même passage : un seul avantage posé, le second appel 409 → test `Utiliser_deux_fois_un_seul_avantage` (tâche 4).
3. **51e client** quand la carte est à 50 participants : pas de tampon pour lui, les 50 continuent → test `Carte_complete_le_51e_n_entre_pas` (tâche 1 en unitaire, tâche 4 en API).
4. **Annuler le paiement d'un 5e lavage** alors que le bon est déjà utilisé : le bon reste, la réponse signale `bonDejaUtilise` → test `Annulation_bon_deja_utilise_reste` (tâche 4).
5. **Avalanche d'inscriptions** : au-delà de la limite horaire de codes vers des numéros sans compte → 429 « réessayez plus tard », les numéros inscrits passent toujours → test `Limite_globale_nouveaux_numeros` (tâche 3).

---

### Task 1 : Règles des offres (domaine)

**Files :**
- Create : `src/AounAuto.Domain/Offres/Offre.cs`, `src/AounAuto.Domain/Offres/Bon.cs`, `src/AounAuto.Domain/Offres/ReglesOffres.cs`
- Test : `tests/AounAuto.Tests/Domain/ReglesOffresTests.cs`

**Interfaces — Produces :**
- `enum TypeDeclencheur { CumulPassages = 1, PremierPassage = 2, ApresPassage = 3, Anniversaire = 4, Campagne = 5 }`
- `enum TypeCadeau { PassageOffert = 1, Remise = 2 }`
- `enum EtatOffre { Brouillon = 1, Active = 2, EnPause = 3, Terminee = 4 }`
- `class Offre { int Id; string Nom; string? Description; EtatOffre Etat; DateTimeOffset? DebutLe; DateTimeOffset? FinLe; TypeDeclencheur Declencheur; TypePoste? PosteDeclencheur; int? NombrePassages; TypeCadeau Cadeau; TypePoste? PosteCadeau /* null = tous */; int Quantite = 1; decimal? Pourcentage; int? MaxClients; int? ValiditeJours; DateTimeOffset CreeLe; bool EstEnCours(DateTimeOffset maintenant) }`
- `class Participation { int OffreId; Guid ClientId; DateTimeOffset InscritLe }` (clé composée)
- `class Bon { Guid Id; int OffreId; Offre Offre; Guid ClientId; DateTimeOffset CreeLe; DateTimeOffset? ExpireLe; Guid? PassageOrigineId; Guid? PassageUtiliseId; DateTimeOffset? UtiliseLe; int? AnneeAnniversaire; bool EstDisponible(DateTimeOffset maintenant) }`
- `record PassageCompte(Guid Id, TypePoste Poste, decimal Montant, DateTimeOffset PayeeLe)`
- `static class ReglesOffres` :
  - `int Tampons(Offre carte, IEnumerable<PassageCompte> payesDepuisInscription, int bonsDejaCrees)` → passages au `PosteDeclencheur` avec `Montant > 0`, modulo `NombrePassages` après retrait des bons créés : `compte − bonsDejaCrees × NombrePassages`.
  - `int BonsACreer(Offre offre, PassageCompte paye, int passagesComptesAvant, bool aDejaUnPassageAuPoste, bool peutEntrer)` → pour `CumulPassages` : 1 si `(passagesComptesAvant + 1) % NombrePassages == 0` ; `ApresPassage` : `Quantite` ; 0 si `Montant == 0`, poste différent, offre pas en cours ou `!peutEntrer`.
  - `bool PeutEntrer(Offre offre, int participants, bool dejaInscrit)` → `dejaInscrit || MaxClients is null || participants < MaxClients`.
  - `decimal MontantApres(TypeCadeau cadeau, decimal? pourcentage, decimal montantAvant)` → `PassageOffert` : 0 ; `Remise` : `Math.Round(montantAvant × (1 − pourcentage/100), 3, AwayFromZero)`.
  - `bool SAppliqueAuPoste(Offre offre, TypePoste poste)` → `PosteCadeau is null || PosteCadeau == poste`.
  - `(DateTimeOffset Debut, DateTimeOffset Fin) MoisAnniversaire(DateOnly naissance, int annee)` → du 1er du mois à minuit Tunis au 1er du mois suivant (29/02 → février de l'année, dernier jour).

- [ ] **Step 1 : Tests qui échouent** dans `ReglesOffresTests` :
  - `Cinquieme_lavage_paye_cree_un_bon` : carte (Lavage, 5), `passagesComptesAvant = 4`, passage Lavage 20 → `BonsACreer == 1` ; avec 3 → 0.
  - `Lavage_offert_ne_compte_pas` : `Montant = 0` → `BonsACreer == 0`, et `Tampons` ignore ce passage.
  - `Lavage_remise_compte` : `Montant = 17` → compte comme tampon (cumul).
  - `Detailing_paye_donne_trois_lavages` : `ApresPassage(Detailing)`, `Quantite = 3`, passage Detailing 144 → 3 ; passage Lavage → 0.
  - `Carte_complete_le_51e_n_entre_pas` : `PeutEntrer(MaxClients 50, participants 50, dejaInscrit false) == false` ; `dejaInscrit true` → true.
  - `Remise_20_pourcent_arrondie` : `MontantApres(Remise, 20, 180) == 144.000m` ; `MontantApres(Remise, 15, 33.335m) == 28.335m` (28,33475 → 28,335) ; `PassageOffert` → 0.
  - `Offre_hors_dates_ou_pas_active_ne_cree_rien` : `Etat = EnPause` ou `FinLe` passée → 0.
  - `Mois_anniversaire_29_fevrier_annee_non_bissextile` : naissance 29/02/2000, 2027 → début 01/02/2027 00:00 Tunis, fin 01/03/2027 00:00 Tunis.
- [ ] **Step 2 :** `dotnet test --filter ReglesOffresTests` → échec de compilation (types absents).
- [ ] **Step 3 :** écrire les types et `ReglesOffres` ci-dessus.
- [ ] **Step 4 :** `dotnet test --filter ReglesOffresTests` → tout passe.
- [ ] **Step 5 :** commit « Offres : règles du domaine ».

### Task 2 : Tables, champs et données de départ

**Files :**
- Modify : `src/AounAuto.Domain/Messagerie/Messagerie.cs` (`Client` : `DateOnly? DateNaissance`, `bool AccepteOffres`, `DateTimeOffset? AccepteOffresLe`)
- Modify : `src/AounAuto.Domain/Atelier/Atelier.cs` (`Passage` : `decimal? MontantAvantRemise`, `Guid? BonId`, `int? OffreUtiliseeId`)
- Modify : `src/AounAuto.Domain/Garage/ReglagesGarage.cs` (`decimal CoutMessageMarketingUsd` = 0.0225, `int LimiteCodesNouveauxParHeure` = 30)
- Create : `src/AounAuto.Domain/Offres/EnvoiOffre.cs` (`class EnvoiOffre { long Id; int OffreId; Guid ClientId; DateTimeOffset Le; string Resultat }`, unique `(OffreId, ClientId)`)
- Create : `src/AounAuto.Infrastructure/Donnees/Configurations/OffresConfiguration.cs`
- Modify : `AounAutoDbContext.cs` (`Offres`, `Participations`, `Bons`, `EnvoisOffres`), `DonneesDepart.cs`
- Migration `Offres`
- Test : `tests/AounAuto.Tests/Infrastructure/OffresDonneesTests.cs`

Contraintes de base : index unique partiel sur `Bons(PassageUtiliseId)` non nul (un bon par passage) ; unique `Bons(OffreId, ClientId, AnneeAnniversaire)` quand `AnneeAnniversaire` non nul ; `Pourcentage` entre 0 et 100 (contrainte CHECK).

Données de départ (`DonneesDepart`, seulement si la table `Offres` est vide) : « Carte fidélité » `Active` (CumulPassages, Lavage, 5, PassageOffert, Lavage, 1, MaxClients 50) ; en `Brouillon` : « −20 % premier detailing » (PremierPassage, Detailing, Remise 20, Detailing), « Lavage d'anniversaire » (Anniversaire, PassageOffert Lavage 1), « 3 lavages après un detailing » (ApresPassage, Detailing, PassageOffert Lavage 3, ValiditeJours 90 — *choix de Claude*), « Promo Aïd » (Campagne, Remise 15, tous postes, sans dates).

- [ ] **Step 1 :** tests `Depart_cree_cinq_offres_dont_la_carte_active` et `Deux_bons_sur_le_meme_passage_refuses` (le second `SaveChanges` lève `DbUpdateException`).
- [ ] **Step 2 :** `dotnet test --filter OffresDonneesTests` → échec.
- [ ] **Step 3 :** entités, configuration, `DonneesDepart`, migration `Offres`.
- [ ] **Step 4 :** `dotnet test` → tout passe (anciens tests compris).
- [ ] **Step 5 :** commit « Offres : tables et offres de départ ».

### Task 3 : Inscription ouverte et politique Client

**Files :**
- Modify : `src/AounAuto.Infrastructure/Comptes/ServiceConnexion.cs`, `src/AounAuto.Api/Comptes/AuthEndpoints.cs`, `src/AounAuto.Api/Program.cs`
- Create : `src/AounAuto.Api/Comptes/LimiteurNouveauxNumeros.cs`
- Test : `tests/AounAuto.Tests/Api/InscriptionApiTests.cs` ; adapter `AuthApiTests` (le test « numéro inconnu ne reçoit pas de code » devient « numéro inconnu reçoit un code »).

**Interfaces — Produces :**
- `ServiceConnexion.DemanderCodeAsync(string telephone, CancellationToken)` → code pour tout numéro sauf compte désactivé ; renvoie `null` seulement pour un compte désactivé.
- `ServiceConnexion.VerifierCodeAsync(...)` → si aucun `Utilisateur` : crée `Utilisateur` (rôle `client`, `NomAffiche = Client.Nom ?? ""`) et la fiche `Client` si absente.
- `bool ServiceConnexion.ACompteAsync(string telephone, CancellationToken)` (pour le limiteur).
- `LimiteurNouveauxNumeros.Autoriser(int limiteParHeure)` : fenêtre fixe d'une heure, en mémoire (singleton).
- Réponse de connexion : `ReponseConnexion(string Jeton, string Nom, IList<string> Roles, bool NomARenseigner)` (vrai pour un client sans nom).
- Politique `"Client"` : `RequireRole(Roles.Client)` + `CompteActifRequirement`.
- `PUT /api/client/nom` `{ nom }` (politique Client) : met à jour `Client.Nom` et `Utilisateur.NomAffiche`, 1 à 60 caractères ; renvoie un nouveau jeton `{ jeton }`.

- [ ] **Step 1 :** tests : `Nouveau_numero_s_inscrit_et_devient_client` (code → connexion → rôles `["client"]`, `nomARenseigner = true`) ; `Client_connu_par_atelier_retrouve_sa_fiche` (passage créé par l'admin, puis connexion → même `Client.Id`, `nomARenseigner = false`) ; `Limite_globale_nouveaux_numeros` (limite réglée à 2 : 3e numéro nouveau → 429 ; le numéro du gérant → 200) ; `Nom_obligatoire_et_borne` (vide → 400, 61 caractères → 400) ; `Client_refuse_sur_routes_atelier` (GET `/api/gerant/passages` → 403).
- [ ] **Step 2 :** `dotnet test --filter "InscriptionApiTests|AuthApiTests"` → échec.
- [ ] **Step 3 :** implémenter (création du compte dans la même transaction que la consommation du code ; si deux connexions créent le compte en même temps, relire l'utilisateur après l'échec d'unicité).
- [ ] **Step 4 :** tests ciblés puis `dotnet test` → passent.
- [ ] **Step 5 :** commit « Comptes clients : inscription ouverte par code WhatsApp ».

### Task 4 : Bons à l'atelier (création, utilisation, annulation, correction)

**Files :**
- Create : `src/AounAuto.Infrastructure/Offres/ServiceOffres.cs`, `src/AounAuto.Api/Gerant/AvantagesEndpoints.cs`
- Modify : `src/AounAuto.Api/Gerant/AtelierEndpoints.cs`, `src/AounAuto.Infrastructure/Caisse/ServiceCorrections.cs`, `DependencyInjection.cs`, `Program.cs`
- Test : `tests/AounAuto.Tests/Api/AvantagesAtelierApiTests.cs`

**Interfaces — Consumes :** tâche 1 (`ReglesOffres`), tâche 2 (tables).
**Produces :**
- `record AvantageDto(string Ref, int OffreId, string Nom, TypeCadeau Cadeau, decimal? Pourcentage, DateTimeOffset? ExpireLe)` — `Ref` = `"bon:{guid}"` ou `"offre:{id}"` (PremierPassage, Campagne).
- `ServiceOffres` :
  - `Task AttribuerApresPaiementAsync(Guid passageId, CancellationToken)` — dans la transaction du passage à « payée » ; inscrit la participation si besoin.
  - `Task<bool> RetirerBonsNesDuPassageAsync(Guid passageId, CancellationToken)` — supprime les bons non utilisés ; renvoie vrai si un bon déjà utilisé reste.
  - `Task<List<AvantageDto>> AvantagesAsync(Guid clientId, TypePoste? poste, CancellationToken)` — bons disponibles + `PremierPassage` (aucun passage payé au poste, pas de bon utilisé de l'offre) + `Campagne` en cours non utilisées ; triés par date d'expiration.
  - `Task<ResultatUtilisation> UtiliserAsync(Guid passageId, string reference, CancellationToken)` — passage `Recue`/`EnCours` avec montant ; pose `MontantAvantRemise`, `MontantTtc`, `BonId`/`OffreUtiliseeId` en une requête conditionnelle (`BonId == null && OffreUtiliseeId == null`) ; pour `offre:{id}`, crée un `Bon` utilisé (trace). Résultats : `Ok`, `DejaUnAvantage` (409), `NonApplicable` (400), `Introuvable` (404).
  - `Task<bool> RetirerAsync(Guid passageId, CancellationToken)` — seulement avant « prête » ; restaure `MontantTtc = MontantAvantRemise`, libère ou supprime le bon de trace.
  - `Task RecalculerRemiseAsync(Passage passage, decimal nouveauMontantAvant)` — utilisé quand le montant change avant « prête ».
- Routes (politique `Atelier`) : `GET /api/gerant/passages/{id}/avantages`, `POST /api/gerant/passages/{id}/avantage` `{ reference }`, `DELETE /api/gerant/passages/{id}/avantage`, `PUT /api/gerant/clients/{telephone}/accepte-offres` `{ accepte }`.
- `PassageDto` gagne `string? Avantage`, `decimal? MontantAvantRemise`, `int NombreAvantages`.
- Atelier : à « payée » → `AttribuerApresPaiementAsync` ; annulation admin → `RetirerBonsNesDuPassageAsync`, réponse `{ envoiWhatsApp, bonDejaUtilise }` ; `/correction` et demande acceptée qui changent poste ou montant → retirer puis réattribuer ; `/correction` accepte 0 si le passage porte un `PassageOffert`. `/etape` vers « prête » accepte `MontantTtc == 0` seulement avec un `PassageOffert` ; le texte libre de « prête » ajoute « (avantage : {nom}) ».

- [ ] **Step 1 :** tests : `Cinquieme_lavage_paye_donne_un_lavage_offert` ; `Lavage_offert_utilise_montant_zero_et_pas_de_tampon` ; `Premier_detailing_moins_20_puis_trois_lavages` (cumul : detailing 180 → 144 payé → 3 bons) ; `Premier_detailing_une_seule_fois` ; `Utiliser_deux_fois_un_seul_avantage` (2e → 409) ; `Avantage_d_un_autre_poste_refuse` (400) ; `Retirer_apres_prete_refuse` ; `Montant_change_remise_recalculee` ; `Annulation_retire_bons_non_utilises` ; `Annulation_bon_deja_utilise_reste` ; `Correction_poste_reevalue_les_bons` ; `Carte_complete_le_51e_n_entre_pas` (MaxClients réglé à 1 en base pour le test) ; `Comptoir_coche_accepte_offres`.
- [ ] **Step 2 :** `dotnet test --filter AvantagesAtelierApiTests` → échec.
- [ ] **Step 3 :** implémenter `ServiceOffres`, routes, branchements atelier et corrections.
- [ ] **Step 4 :** `dotnet test` → tout passe (dont `AtelierApiTests`, `CaisseApiTests`, `CorrectionsApiTests`).
- [ ] **Step 5 :** commit « Offres : bons à l'atelier ».

### Task 5 : Remises dans la caisse

**Files :** Modify `src/AounAuto.Api/Caisse/LectureCaisse.cs` ; Test `tests/AounAuto.Tests/Api/CaisseApiTests.cs`.

**Produces :** `RecetteDto` gagne `string? Avantage`, `decimal? MontantAvantRemise` ; `CaisseJourDto` gagne `decimal TotalRemises` (somme de `MontantAvantRemise − MontantTtc` des recettes du jour). Le bénéfice ne change pas de règle.

- [ ] **Step 1 :** test `Caisse_affiche_remises_du_jour` (lavage 20 offert + detailing 180 à −20 % → recettes 144, `totalRemises = 56.000`, la recette du detailing porte le nom de l'offre).
- [ ] **Step 2 :** lancer → échec. **Step 3 :** implémenter. **Step 4 :** `dotnet test --filter CaisseApiTests` → passe.
- [ ] **Step 5 :** commit « Caisse : remises des offres ».

### Task 6 : API de l'espace client

**Files :** Create `src/AounAuto.Api/Client/EspaceClientEndpoints.cs` ; Modify `Program.cs` ; Test `tests/AounAuto.Tests/Api/EspaceClientApiTests.cs`.

**Produces (politique `Client`, client retrouvé par `phone_number`) :**
- `GET /api/client/accueil` → `AccueilClientDto(string Nom, List<CarteDto> Cartes, List<AvantageDto> Avantages, List<VoitureEnCoursDto> EnCours, List<VisiteDto> Visites)` ; `CarteDto(string Nom, int Tampons, int Sur, bool Inscrit, bool Complete)` (une par offre `CumulPassages` active ; `Complete` = plus de place et pas inscrit) ; `VoitureEnCoursDto(string Immatriculation, EtapePassage Etape, DateTimeOffset FinPrevueLe, decimal? Montant)` ; `VisiteDto(DateTimeOffset PayeeLe, TypePoste Poste, decimal Montant, string? Avantage)` (20 dernières).
- `GET /api/client/profil` → `ProfilDto(string Nom, string Telephone, DateOnly? DateNaissance, bool AccepteOffres)`.
- `PUT /api/client/profil` `{ dateNaissance?, accepteOffres }` : date acceptée seulement si vide en base (sinon 409 « demandez au garage ») et entre 1920 et aujourd'hui ; si saisie pendant le mois d'anniversaire, crée le bon de l'année (via tâche 7, `ServiceOffres.CreerBonAnniversaireAsync`).
- Si aucune fiche `Client` (cas impossible après la tâche 3) → 404.

- [ ] **Step 1 :** tests : `Accueil_montre_carte_3_sur_5` ; `Accueil_montre_voiture_en_cours_et_visites` ; `Client_ne_voit_pas_un_autre_client` (deux clients, chacun ne voit que ses passages ; `GET /api/gerant/passages/{idAutre}/avantages` avec jeton client → 403) ; `Date_naissance_une_seule_fois` ; `Desinscription_offres` ; `Carte_complete_affichee`.
- [ ] **Step 2 :** lancer → échec. **Step 3 :** implémenter. **Step 4 :** `dotnet test` → passe.
- [ ] **Step 5 :** commit « Espace client : API ».

### Task 7 : Anniversaire (bon + WhatsApp)

**Files :** Create `src/AounAuto.Api/AnniversairesDuJour.cs` ; Modify `ServiceOffres.cs`, `Program.cs` (tâche Hangfire `anniversaires`, `Cron.Daily(7)` UTC = 8 h à Tunis) ; Test `tests/AounAuto.Tests/Api/AnniversaireApiTests.cs`.

**Produces :**
- `ServiceOffres.CreerBonAnniversaireAsync(Guid clientId, CancellationToken)` → bon valable jusqu'à la fin du mois (`ReglesOffres.MoisAnniversaire`), unique par année (index de la tâche 2), seulement si l'offre `Anniversaire` est en cours.
- `AnniversairesDuJour.ExecuterAsync(CancellationToken)` (`[AutomaticRetry(Attempts = 0)]`) : le 1er du mois, bons pour les clients nés ce mois ; chaque jour, pour les clients dont c'est l'anniversaire et `AccepteOffres`, message `MessagesClient.PrevenirAsync(client, texte, "anniversaire", [nom, nomGarage, nomCadeau, finMois])`, une fois par an (trace `EnvoiOffre` avec l'offre anniversaire et `Resultat`).

- [ ] **Step 1 :** tests (horloge factice) : `Premier_du_mois_cree_les_bons` ; `Jour_anniversaire_message_si_accepte` (`EnvoiFactice` reçoit le modèle `anniversaire`) ; `Pas_de_message_sans_accord` ; `Pas_deux_fois_la_meme_annee` ; `Offre_en_brouillon_rien`.
- [ ] **Step 2 :** lancer → échec. **Step 3 :** implémenter. **Step 4 :** `dotnet test` → passe.
- [ ] **Step 5 :** commit « Offres : anniversaire ».

### Task 8 : Page Offres de l'admin (API) et envoi des promos

**Files :** Create `src/AounAuto.Api/Gerant/OffresEndpoints.cs`, `src/AounAuto.Api/EnvoiPromo.cs` ; Modify `src/AounAuto.Infrastructure/WhatsApp/ReceptionWhatsApp.cs` (STOP), `Program.cs` ; Test `tests/AounAuto.Tests/Api/OffresApiTests.cs`.

**Produces (politique `Gerant`) :**
- `GET /api/gerant/offres` → `OffreGerantDto(... tous les champs d'Offre ..., int Participants, int BonsUtilises, bool Utilisee)` ; `POST` (crée en `Brouillon`) ; `PUT /{id}` ; `PUT /{id}/etat` `{ etat }`.
- Validation : `CumulPassages` exige `NombrePassages` 2–50 et `PosteDeclencheur` ; `Remise` exige `Pourcentage` 1–100 ; `PassageOffert` exige `PosteCadeau` et `Quantite` 1–10 ; `Campagne` exige `DebutLe < FinLe` pour passer `Active`. Une offre `Utilisee` (au moins un bon ou une participation) refuse tout changement de `Declencheur`, `Cadeau`, `PosteDeclencheur`, `PosteCadeau`, `NombrePassages`, `Pourcentage`, `Quantite` (409).
- `GET /api/gerant/offres/{id}/envoi` → `ApercuEnvoiDto(int Destinataires, decimal CoutEstimeUsd)` (clients `AccepteOffres` sans `EnvoiOffre` pour cette offre ; coût = nombre × `CoutMessageMarketingUsd`).
- `POST /api/gerant/offres/{id}/envoi` → seulement `Campagne` `Active` ; met en file Hangfire `EnvoiPromo.ExecuterAsync(offreId)` ; 202. `EnvoiPromo` envoie un par un via `MessagesClient` (modèle `offre_promo`, paramètres `[nom, description, nomGarage, finLe jj/MM]`) et écrit `EnvoiOffre` avant l'envoi (unicité = pas de doublon si relancé).
- `PUT /api/gerant/clients/{telephone}/date-naissance` `{ dateNaissance }` : seul l'admin corrige une date déjà saisie (test `Admin_corrige_date_naissance`).
- `ReceptionWhatsApp` : un message entrant dont le texte nettoyé vaut `stop` / `STOP` / `arrêt` passe `AccepteOffres = false` (le message est quand même enregistré).

- [ ] **Step 1 :** tests : `Comptoir_refuse_sur_offres` (403) ; `Creer_et_activer_une_campagne` ; `Offre_utilisee_type_verrouille` ; `Apercu_compte_seulement_les_accords` ; `Envoi_une_fois_par_client` (appeler `EnvoiPromo` deux fois → un message par client) ; `Stop_desinscrit`.
- [ ] **Step 2 :** lancer → échec. **Step 3 :** implémenter. **Step 4 :** `dotnet test` → passe.
- [ ] **Step 5 :** commit « Offres : page admin et envoi des promos ».

### Task 9 : Écrans (Blazor)

**Files :**
- Modify : `src/AounAuto.UI/Pages/Accueil.razor` (branche `client` à la place de « Bientôt disponible » : composant `EspaceClient`), `Connexion.razor` (si `NomARenseigner`, demander le prénom avant d'aller à l'accueil), `Atelier.razor` (bouton « Avantages (n) », dialogue liste + Utiliser/Retirer, case « accepte les offres WhatsApp »), `Caisse.razor` (nom de l'avantage sur la recette, ligne « Remises du jour »), `Services/ClientApi.cs`, `Services/Contrats.cs`
- Create : `src/AounAuto.UI/Pages/EspaceClient.razor`, `src/AounAuto.UI/Pages/ProfilClient.razor` (`/profil`), `src/AounAuto.UI/Pages/Offres.razor` (`/offres`, admin : liste avec état et `participants/MaxClients`, formulaire par type, aperçu puis confirmation d'envoi montrant destinataires et coût), carte « Offres » sur l'accueil admin.

Mise en page de l'accueil client : celle de la conception, section 6 (carte avec pastilles ●○, bons, voiture en cours, visites).

- [ ] **Step 1 :** `dotnet build` → 0 erreur, 0 avertissement nouveau.
- [ ] **Step 2 :** lancer l'appli (`dotnet run --project src/AounAuto.Api --urls http://localhost:5281`, port libre si 5280 est pris) ; vérifier dans le navigateur en 375 px de large : inscription d'un nouveau numéro (code simulé) → prénom → accueil client ; admin : voiture lavage payée 5 fois pour ce numéro → « lavage offert » proposé à la 6e, utilisé → montant 0 → caisse « Remises du jour » ; page Offres : activer « Promo Aïd » avec dates, aperçu d'envoi.
- [ ] **Step 3 :** commit « Espace client et offres : écrans ».

### Task 10 : Documentation et vérification finale

**Files :** Modify `CLAUDE.md` (section « Décisions du 09/12/2026 (espace client et offres) »), `docs/developpement.md` (modèles Meta `offre_promo` et `anniversaire` : catégorie Marketing, textes et paramètres ; tâche Hangfire `anniversaires`).

- [ ] **Step 1 :** écrire la documentation.
- [ ] **Step 2 :** `dotnet test` → tous les tests passent ; noter le nombre.
- [ ] **Step 3 :** commit « Espace client : documentation » et push.
