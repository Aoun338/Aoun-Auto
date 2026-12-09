# Caisse journalière — plan de réalisation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** caisse du jour (recettes de l'atelier, dépenses par colonne, bénéfice par service, fermeture), comptes « Comptoir », et
demandes de correction validées par l'admin.

**Architecture :** recettes recalculées depuis `Passage` (payées, jour de `PayeeLe` à Tunis), dépenses et clôtures dans leurs tables,
calcul pur `CalculCaisse` dans le domaine. Politique `Atelier` (gérant ou employé actif) pour l'atelier et la caisse ; le rôle `gerant`
est l'admin. Corrections du comptoir sur le passé = `DemandeCorrection` appliquée par l'admin.

**Tech Stack :** .NET 10, ASP.NET Core minimal API, EF Core + Npgsql, ASP.NET Core Identity, Blazor + MudBlazor, xUnit + Testcontainers.

**Spec :** `docs/superpowers/specs/2026-12-09-caisse-journaliere-design.md`

## Global Constraints

- Français partout (code métier, messages, interface). Montants TTC en dinars, `decimal(10,3)` (convention déjà globale du `DbContext`).
- Jour = date à Tunis : `HeureTunisie` (UTC+1 fixe). Heure : `TimeProvider` injecté, jamais `DateTime.Now`.
- Arrondis à 3 décimales, `MidpointRounding.AwayFromZero`.
- Admin = rôle `gerant` ; Comptoir = rôle `employe`. Affichés « Admin » / « Comptoir ».
- Les URL existantes `/api/gerant/passages` restent ; nouvelles routes caisse sous `/api/caisse` ; routes admin sous `/api/gerant`.
- Jamais d'envoi WhatsApp réel dans les tests (`EnvoiFactice`, `WhatsApp:Simulation`).
- Commits fréquents sur `caisse-journaliere`, message en français + `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Tests : `dotnet test` (Docker démarré).

## Review Focus

1. **Compte comptoir désactivé avec un jeton encore valide (7 jours)** : il doit être refusé tout de suite (403), pas à l'expiration → test `Compte_desactive_refuse_meme_avec_jeton` (tâche 4).
2. **Minuit à Tunis** : une voiture payée à 23:30 UTC le 09/12 compte le 10/12 → test `Payee_a_23h30_utc_compte_le_lendemain_a_tunis` (tâche 5).
3. **Double clic sur « Fermer la caisse »** : une seule clôture, le second appel 409 → test `Fermeture_en_double_une_seule_cloture` (tâche 5).
4. **Demande acceptée deux fois** (double clic admin) : appliquée une seule fois → test `Accepter_deux_fois_applique_une_fois` (tâche 6).
5. **Montant saisi avec virgule ou négatif / zéro** dans une dépense : 400 explicite, rien d'enregistré → test `Depense_montant_nul_ou_negatif_400` (tâche 5).

---

### Task 1 : Paiement d'une voiture durci

**Files :**
- Modify : `src/AounAuto.Api/Gerant/AtelierEndpoints.cs` (route `PUT /{id}/etape`)
- Test : `tests/AounAuto.Tests/Api/AtelierApiTests.cs`

**Interfaces :**
- Produces : `PUT /api/gerant/passages/{id}/etape` `{ etape: "Payee" }` → 200 seulement depuis « prête » ; 400 sinon.
  `PUT …/etape` sur une voiture payée → 400, sauf admin avec `{ etape: "Prete" }` (annulation du paiement : `Etape = Prete`, `PayeeLe = null`).

- [ ] **Step 1 : tests qui échouent**
  - `Payee_depuis_recue_400` : passage reçu avec montant 30 → `Payee` → 400, étape toujours `Recue`, `PayeeLe` null.
  - `Payee_double_clic_garde_la_premiere_heure` : horloge fixe (`FakeTimeProvider` ou horloge de test existante) ; prête, payée à T1,
    nouvel appel `Payee` à T2 → 200 ou 400, mais `PayeeLe == T1`.
  - `Payee_ne_revient_pas_en_cours` : payée puis `EnCours` → 400, étape `Payee`.
  - `Admin_annule_un_paiement` : payée puis `Prete` par le gérant → 200, `Etape == Prete`, `PayeeLe == null`, aucun message WhatsApp envoyé.
- [ ] **Step 2 :** `dotnet test --filter AtelierApiTests` → les 4 tests échouent.
- [ ] **Step 3 :** dans la route : `Payee` = `ExecuteUpdateAsync` conditionnel `Etape == Prete` (pose `Etape`, `PayeeLe`) ; 0 ligne et
  étape ≠ `Payee` → 400 « La voiture doit être prête avant d'être payée. » ; 0 ligne et déjà payée → 200 sans rien changer.
  Voiture payée + autre étape : `Prete` et utilisateur `gerant` → annulation (sans message « prête » au client) ; sinon 400
  « Une voiture payée ne change plus. » (la vérification de rôle prendra son sens à la tâche 4, quand l'employé aura accès).
- [ ] **Step 4 :** `dotnet test --filter AtelierApiTests` → tout passe (anciens tests compris).
- [ ] **Step 5 :** commit « Atelier : payée seulement depuis prête, annulation par l'admin ».

### Task 2 : Domaine de la caisse et calcul

**Files :**
- Create : `src/AounAuto.Domain/Caisse/Caisse.cs` (types ci-dessous), `src/AounAuto.Domain/Caisse/CalculCaisse.cs`
- Modify : `src/AounAuto.Domain/RendezVous/RendezVous.cs` (`HeureTunisie`)
- Test : `tests/AounAuto.Tests/Domain/CalculCaisseTests.cs`, `tests/AounAuto.Tests/Domain/DepenseTests.cs`

**Interfaces (Produces) :**
- `enum ColonneDepense { Lavage = 1, Mecanique = 2, Detailing = 3, Commun = 4 }`
- `class Depense` : `Guid Id`, `DateOnly Jour`, `string Libelle`, `decimal Montant`, `ColonneDepense Colonne`, `DateTimeOffset CreeLe`,
  `Guid CreeePar` ; `static Depense Creer(DateOnly jour, string? libelle, decimal montant, ColonneDepense colonne, Guid par, DateTimeOffset le)` ;
  `void Modifier(string? libelle, decimal montant, ColonneDepense colonne)`. Règles → `ArgumentException` : libellé vide ou > 200,
  montant ≤ 0, colonne non définie. Libellé `Trim()`, montant arrondi à 3 décimales.
- `class ClotureCaisse` : `DateOnly Jour` (clé), `DateTimeOffset FermeeLe`, `Guid FermeePar`, `decimal RecettesLavage`, `RecettesDetailing`,
  `RecettesMecanique`, `int NombreVoitures`, `decimal DepensesLavage`, `DepensesDetailing`, `DepensesMecanique`, `DepensesCommunes` ;
  `decimal TotalRecettes`, `decimal TotalDepenses`, `decimal Benefice` (calculés, non stockés).
- `enum TypeCorrection { AjoutDepense = 1, ModificationDepense = 2, SuppressionDepense = 3, CorrectionPassage = 4 }`,
  `enum StatutDemande { EnAttente = 1, Acceptee = 2, Refusee = 3 }`.
- `class DemandeCorrection` : champs du spec (`Id`, `Jour`, `Type`, `DepenseId?`, `PassageId?`, `Libelle?`, `Montant?`, `Colonne?`,
  `MontantTtc?`, `Poste?` (`TypePoste?`), `Motif`, `DemandeePar`, `DemandeeLe`, `Statut`, `TraiteePar?`, `TraiteeLe?`).
  `static DemandeCorrection Creer(...)` vérifie : motif obligatoire (≤ 500) ; `AjoutDepense` exige libellé/montant/colonne valides ;
  `ModificationDepense` exige `DepenseId` + valeurs ; `SuppressionDepense` exige `DepenseId` ; `CorrectionPassage` exige `PassageId`,
  `MontantTtc > 0` et `Poste`.
- `sealed record ColonneResume(string Nom, decimal Recettes, decimal Depenses, decimal Benefice)`
- `sealed record ResumeCaisse(ColonneResume LavageDetailing, ColonneResume Mecanique, ColonneResume Commun, decimal TotalRecettes,
  decimal TotalDepenses, decimal Benefice, decimal TvaIncluse, int NombreVoitures)`
- `static class CalculCaisse` : `ResumeCaisse Calculer(IEnumerable<(TypePoste Poste, decimal Montant)> recettes,
  IEnumerable<(ColonneDepense Colonne, decimal Montant)> depenses, decimal tauxTva)` ;
  `ClotureCaisse Cloturer(DateOnly jour, DateTimeOffset le, Guid par, IEnumerable<(TypePoste, decimal)> recettes, IEnumerable<(ColonneDepense, decimal)> depenses)` ;
  `ResumeCaisse Depuis(ClotureCaisse c, decimal tauxTva)`.
  Noms de colonne : « Lavage + detailing », « Mécanique », « Commun ». `TauxTva` est une fraction (0,19) — vérifier la valeur de
  `DonneesDepart` ; si c'est 19, diviser par 100.
- `HeureTunisie.Jour(DateTimeOffset instant) : DateOnly`, `HeureTunisie.DebutJourUtc(DateOnly jour) : DateTimeOffset`.

- [ ] **Step 1 : tests qui échouent** (`CalculCaisseTests`)
  - `Recettes_et_depenses_par_colonne` : recettes Lavage 20, Detailing 500, Mécanique 120 ; dépenses Lavage 35,5, Mécanique 80,
    Commun 25 ; TVA 0,19 → LavageDetailing (520 ; 35,5 ; 484,5), Mécanique (120 ; 80 ; 40), Commun (0 ; 25 ; −25),
    totaux 640 / 140,5, bénéfice 499,5, TVA incluse 102,185, `NombreVoitures` 3.
  - `Journee_vide_tout_a_zero`.
  - `Cloture_puis_Depuis_redonne_le_meme_resume`.
  - `DepenseTests` : `Montant_nul_ou_negatif_refuse` (0 et −5), `Libelle_vide_refuse`, `Libelle_nettoye_et_montant_arrondi`
    (« ␠Produits␠ », 12,3456 → « Produits », 12,346).
  - `Jour_tunis` : `HeureTunisie.Jour(2026-12-09T23:30Z) == 2026-12-10`.
- [ ] **Step 2 :** `dotnet test --filter "CalculCaisseTests|DepenseTests"` → échec de compilation / tests rouges.
- [ ] **Step 3 :** écrire les types et `CalculCaisse`.
- [ ] **Step 4 :** mêmes tests → verts.
- [ ] **Step 5 :** commit « Caisse : domaine et calcul du résumé ».

### Task 3 : Base de données

**Files :**
- Create : `src/AounAuto.Infrastructure/Donnees/Configurations/CaisseConfiguration.cs`, migration `Caisse` (`dotnet ef migrations add Caisse -p src/AounAuto.Infrastructure -s src/AounAuto.Api`)
- Modify : `src/AounAuto.Infrastructure/Donnees/AounAutoDbContext.cs`, `.../AtelierConfiguration.cs`
- Test : `tests/AounAuto.Tests/Infrastructure/CaisseDonneesTests.cs`

**Interfaces (Produces) :** `DbSet<Depense> Depenses`, `DbSet<ClotureCaisse> CloturesCaisse`, `DbSet<DemandeCorrection> DemandesCorrection`.
Tables `Depenses` (index `Jour`, `Libelle` 200), `CloturesCaisse` (clé `Jour`), `DemandesCorrection` (index `Statut`, `Motif` 500) ;
énumérations stockées en texte (comme `Passage`). Index `Passages(Etape, PayeeLe)`.

- [ ] **Step 1 : test** `Depense_cloture_et_demande_aller_retour` : enregistrer puis relire une de chaque, valeurs identiques ;
  `Deux_clotures_meme_jour_refusees` : la seconde `SaveChanges` lève `DbUpdateException`.
- [ ] **Step 2 :** `dotnet test --filter CaisseDonneesTests` → rouge.
- [ ] **Step 3 :** configurations + `DbSet` + migration.
- [ ] **Step 4 :** test vert.
- [ ] **Step 5 :** commit « Caisse : tables et migration ».

### Task 4 : Comptes comptoir et politique « Atelier »

**Files :**
- Create : `src/AounAuto.Api/Gerant/ComptesEndpoints.cs`, `src/AounAuto.Api/Comptes/CompteActif.cs`
- Modify : `src/AounAuto.Api/Program.cs`, `src/AounAuto.Api/Gerant/AtelierEndpoints.cs` (politique), `src/AounAuto.Infrastructure/Comptes/ServiceConnexion.cs`
- Test : `tests/AounAuto.Tests/Api/ComptesApiTests.cs`

**Interfaces (Produces) :**
- Politique `"Atelier"` : rôle `gerant` ou `employe` **et** `CompteActifRequirement` (le handler lit `sub`, refuse si l'utilisateur
  n'existe plus ou si `LockoutEnd > maintenant`). Appliquée à `/api/gerant/passages` et à tout `/api/caisse`.
- `GET /api/gerant/comptes` → `[{ id, nom, telephone, role: "Admin"|"Comptoir", actif }]`
- `POST /api/gerant/comptes` `{ telephone, nom }` → 201 `{ id }` ; rôle `employe`. 400 numéro invalide / nom vide ; 409 numéro déjà inscrit.
- `PUT /api/gerant/comptes/{id}/actif` `{ actif }` → 204 ; désactiver = `LockoutEnabled = true`, `LockoutEnd = DateTimeOffset.MaxValue` ;
  réactiver = `LockoutEnd = null`. Sur un compte `gerant` → 400 « Le compte admin ne peut pas être désactivé. »
- `ServiceConnexion.DemanderCodeAsync` : renvoie null si le compte est verrouillé.
- Helpers de test : `ApiFactory.CreerComptoirAsync(HttpClient admin, string telephone) : Task<Guid>`, et `ClientComptoir`.

- [ ] **Step 1 : tests qui échouent**
  - `Admin_cree_un_comptoir_qui_se_connecte` : création, connexion → rôle `employe`.
  - `Comptoir_voit_l_atelier_mais_pas_le_catalogue` : `GET /api/gerant/passages` 200, `GET /api/gerant/catalogue/services` 403,
    `GET /api/gerant/comptes` 403.
  - `Numero_deja_inscrit_409`.
  - `Compte_desactive_refuse_meme_avec_jeton` : comptoir connecté, l'admin le désactive → `GET /api/gerant/passages` 403 avec l'ancien
    jeton ; `POST /api/auth/code` ne renvoie plus de `codeSimulation`.
  - `Admin_ne_peut_pas_se_desactiver`.
  - `Comptoir_ne_peut_pas_annuler_un_paiement` (complète la tâche 1) : payée puis `Prete` par le comptoir → 400.
- [ ] **Step 2 :** `dotnet test --filter ComptesApiTests` → rouge.
- [ ] **Step 3 :** implémenter (handler enregistré en scoped, `AddPolicy("Atelier", …)`).
- [ ] **Step 4 :** `dotnet test` complet → vert.
- [ ] **Step 5 :** commit « Comptes comptoir et accès atelier ».

### Task 5 : API de la caisse (lecture, dépenses, fermeture)

**Files :**
- Create : `src/AounAuto.Api/Caisse/CaisseEndpoints.cs`, `src/AounAuto.Api/Caisse/LectureCaisse.cs`
- Modify : `src/AounAuto.Api/Program.cs` (`app.MapCaisse()`)
- Test : `tests/AounAuto.Tests/Api/CaisseApiTests.cs`

**Interfaces (Produces) :**
- `LectureCaisse.LireAsync(AounAutoDbContext db, DateOnly jour, DateTimeOffset maintenant, CancellationToken ct) : Task<CaisseJourDto>`
  (réutilisée par la tâche 6).
- `CaisseJourDto(DateOnly Jour, bool Fermee, DateTimeOffset? FermeeLe, string? FermeePar, ResumeCaisse Resume, ResumeCaisse? ALaFermeture,
  decimal? EcartDepuisFermeture, List<RecetteDto> Recettes, List<DepenseDto> Depenses, List<AEncaisserDto> AEncaisser,
  bool ModifiableParComptoir)`
  - `RecetteDto(Guid PassageId, string Immatriculation, string? Client, TypePoste Poste, decimal Montant, DateTimeOffset PayeeLe)`
  - `DepenseDto(Guid Id, string Libelle, decimal Montant, ColonneDepense Colonne)`
  - `AEncaisserDto(Guid PassageId, string Immatriculation, string? Client, string Telephone, decimal Montant, DateTimeOffset PreteLe)`
  - `Resume` = toujours les chiffres réels ; `ALaFermeture` = `CalculCaisse.Depuis(cloture)` ; `EcartDepuisFermeture = Resume.Benefice − ALaFermeture.Benefice`
    (null si ouverte).
  - `ModifiableParComptoir = jour == aujourd'hui && !Fermee`.
- `GET /api/caisse/{jour:datetime}` (format `yyyy-MM-dd`) ; jour futur → 400.
- `POST /api/caisse/{jour}/depenses` `{ libelle, montant, colonne }` → 201 `{ id }` ; `PUT /api/caisse/depenses/{id}` → 204 ;
  `DELETE /api/caisse/depenses/{id}` → 204. Comptoir hors jour modifiable → 403 `{ erreur: "Ce jour est fermé ou passé : envoyez une demande de correction." }`.
  Admin : toujours permis (jour futur → 400). `ArgumentException` du domaine → 400 `{ erreur }`.
- `POST /api/caisse/{jour}/fermeture` → 200 `CaisseJourDto` ; jour futur 400 ; déjà fermé 409 (l'unicité de `Jour` attrape la course).

- [ ] **Step 1 : tests qui échouent** (horloge fixe au 09/12/2026 14:00 Tunis)
  - `Resume_du_jour_par_service` : 3 voitures payées (lavage 20, detailing 500, mécanique 120) + dépenses → mêmes chiffres que la tâche 2.
  - `Voiture_prete_non_payee_dans_a_encaisser`.
  - `Payee_a_23h30_utc_compte_le_lendemain_a_tunis`.
  - `Comptoir_ajoute_depense_du_jour` 201 ; `Comptoir_depense_jour_passe_403` ; `Comptoir_depense_apres_fermeture_403`.
  - `Admin_modifie_depense_jour_ferme` 204 et l'écart apparaît.
  - `Depense_montant_nul_ou_negatif_400`.
  - `Fermeture_enregistre_les_totaux` ; `Fermeture_en_double_une_seule_cloture` (5 appels parallèles → un seul 200, `CloturesCaisse` = 1 ligne).
  - `Payee_apres_fermeture_compte_jour_j_avec_ecart` : fermer, puis payer une voiture 45 → `Resume.TotalRecettes` +45,
    `EcartDepuisFermeture == 45`.
  - `Jour_futur_400`.
- [ ] **Step 2 :** `dotnet test --filter CaisseApiTests` → rouge.
- [ ] **Step 3 :** implémenter. Recettes : `Passages` `Etape == Payee && PayeeLe >= DebutJourUtc(jour) && PayeeLe < DebutJourUtc(jour+1)`.
- [ ] **Step 4 :** vert.
- [ ] **Step 5 :** commit « Caisse : résumé du jour, dépenses et fermeture ».

### Task 6 : Corrections (admin direct et demandes du comptoir)

**Files :**
- Create : `src/AounAuto.Api/Caisse/CorrectionsEndpoints.cs`, `src/AounAuto.Infrastructure/Caisse/ServiceCorrections.cs`
- Modify : `src/AounAuto.Api/Gerant/AtelierEndpoints.cs`, `src/AounAuto.Infrastructure/DependencyInjection.cs`, `src/AounAuto.Api/Program.cs`
- Test : `tests/AounAuto.Tests/Api/CorrectionsApiTests.cs`

**Interfaces (Produces) :**
- Admin : `PUT /api/gerant/passages/{id}/correction` `{ montantTtc, poste }` sur une voiture payée → 204 ; non payée → 400.
- `POST /api/caisse/demandes` `{ jour, type, depenseId?, passageId?, libelle?, montant?, colonne?, montantTtc?, poste?, motif }` → 201
  (politique `Atelier`) ; validation du domaine → 400.
- `GET /api/caisse/demandes?statut=EnAttente` : admin = toutes ; comptoir = les siennes. Chaque élément porte « avant » (valeurs
  actuelles de la dépense / du passage) et « après ».
- `POST /api/gerant/demandes/{id}/accepter` → 200 ; `…/refuser` → 200 (admin). Passage `EnAttente → Acceptee` par
  `ExecuteUpdate` conditionnel dans une transaction avec l'application ; déjà traitée → 409 ; cible disparue → 409
  « La dépense n'existe plus : refusez la demande. » et la demande reste en attente.
- `ServiceCorrections` : `CreerAsync`, `AccepterAsync(Guid id, Guid admin, CancellationToken)`, `RefuserAsync(...)`.
  Après création : alerte WhatsApp à `Comptes:TelephoneGerant` avec `IEnvoiWhatsApp.EnvoyerModeleAsync(tel, "demande_correction_caisse", "fr",
  [nomComptoir, jour "dd/MM", résumé court], ct)` ; `ErreurWhatsApp` journalisée, pas d'erreur renvoyée.
  Constante `ServiceCorrections.ModeleDemande = "demande_correction_caisse"` (texte à faire valider par Meta :
  « {{1}} demande une correction de la caisse du {{2}} : {{3}}. Ouvrez l'appli pour valider. »).

- [ ] **Step 1 : tests qui échouent**
  - `Admin_corrige_montant_et_poste_d_une_voiture_payee` (la caisse du jour suit).
  - `Comptoir_ne_peut_pas_corriger_une_voiture_payee_directement` → 403.
  - `Demande_ajout_depense_acceptee_s_applique` ; `Demande_refusee_ne_change_rien` ;
    `Demande_suppression_acceptee_supprime` ; `Demande_correction_passage_acceptee`.
  - `Accepter_deux_fois_applique_une_fois` (2 appels parallèles → une seule dépense créée).
  - `Demande_sur_depense_supprimee_409_reste_en_attente`.
  - `Demande_previent_l_admin_sur_whatsapp` (`EnvoiFactice.Modeles` contient `demande_correction_caisse` vers `ApiFactory.TelephoneGerant`) ;
    `Echec_whatsapp_demande_quand_meme_creee`.
  - `Comptoir_voit_seulement_ses_demandes`.
- [ ] **Step 2 :** `dotnet test --filter CorrectionsApiTests` → rouge.
- [ ] **Step 3 :** implémenter.
- [ ] **Step 4 :** `dotnet test` complet → vert.
- [ ] **Step 5 :** commit « Caisse : corrections de l'admin et demandes du comptoir ».

### Task 7 : Interface (caisse, demandes, comptes) et documentation

**Files :**
- Create : `src/AounAuto.UI/Pages/Caisse.razor`, `src/AounAuto.UI/Pages/Demandes.razor`, `src/AounAuto.UI/Pages/Comptes.razor`
- Modify : `src/AounAuto.UI/Services/ClientApi.cs`, `src/AounAuto.UI/Services/Contrats.cs`, `src/AounAuto.UI/Pages/Accueil.razor`,
  `src/AounAuto.UI/Pages/Atelier.razor` (`Roles = "gerant,employe"`), `CLAUDE.md`, `docs/mise-en-ligne.md` (modèle Meta à valider)
- Test : `tests/AounAuto.Tests/Api/HebergementWebTests.cs` si une route d'appli doit être servie ; sinon vérification manuelle.

**Interfaces :** consomme les routes des tâches 4 à 6.

- [ ] **Step 1 :** `ClientApi` : `CaisseAsync(DateOnly)`, `AjouterDepenseAsync`, `ModifierDepenseAsync`, `SupprimerDepenseAsync`,
  `FermerCaisseAsync`, `DemanderCorrectionAsync`, `DemandesAsync`, `AccepterDemandeAsync`, `RefuserDemandeAsync`, `ComptesAsync`,
  `CreerCompteAsync`, `ChangerActifAsync`, `CorrigerPassageAsync`, `AnnulerPaiementAsync` ; contrats miroirs des DTO (`Contrats.cs`).
- [ ] **Step 2 :** `Caisse.razor` (`/caisse`, `Roles = "gerant,employe"`) selon la maquette du spec : flèches jour précédent / suivant
  (suivant désactivé aujourd'hui), trois cartes, bénéfice du jour + TVA incluse, dépenses (ajout / modification / suppression si
  autorisé, sinon « Demander une correction » avec motif), recettes, à encaisser, « Fermer la caisse » avec `MudDialog` de confirmation,
  bandeau jour fermé + « Total à la fermeture » + « Modifié après fermeture : +X DT » si écart ≠ 0. Admin sur une recette : « Corriger ».
- [ ] **Step 3 :** `Demandes.razor` (`/demandes`, admin) : liste en attente, avant / après, motif, Accepter / Refuser ; `Comptes.razor`
  (`/comptes`, admin) : liste, création (numéro + nom), interrupteur actif.
- [ ] **Step 4 :** `Accueil.razor` : `AuthorizeView Roles="gerant,employe"` ; comptoir = cartes Atelier et Caisse ; admin = toutes +
  Caisse, Demandes (compteur en attente), Comptes. Atelier : bouton « Annuler le paiement » pour l'admin sur une voiture payée.
- [ ] **Step 5 :** `dotnet build` sans erreur ni nouvel avertissement ; `dotnet test` complet vert.
- [ ] **Step 6 :** lancer l'appli (`docs/developpement.md` §3), parcours manuel : créer un comptoir, payer une voiture, ajouter une
  dépense, fermer, voir l'écart après un paiement tardif, demande de correction acceptée. Captures d'écran téléphone.
- [ ] **Step 7 :** `CLAUDE.md` (section décisions caisse + rôles) et `docs/mise-en-ligne.md` (modèle `demande_correction_caisse` à
  créer dans Meta, catégorie Utilité). Commit « Caisse : écrans et documentation ».
