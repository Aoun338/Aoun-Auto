# Étape 3 — Appli du gérant (PWA) et connexion par téléphone : plan d'implémentation

> **Pour les agents :** sous-skill requis : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases à cocher (`- [ ]`).

**Objectif :** le gérant se connecte avec son numéro et un code (simulé), arrive sur un accueil selon son rôle, et modifie le catalogue et les réglages depuis une appli installable sur téléphone.

**Architecture :** ASP.NET Core Identity (utilisateurs + rôles) dans la même base, jetons JWT émis par l'API. Code à usage unique stocké haché en base ; en mode simulation, l'API le renvoie dans la réponse pour l'afficher à l'écran. Interface : Blazor WebAssembly PWA (`AounAuto.Web`) servie par l'API (même origine), composants dans une Razor Class Library (`AounAuto.UI`) réutilisable plus tard par MAUI. MudBlazor.

**Stack :** .NET 10, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.Components.WebAssembly(.Server)`, MudBlazor, `Microsoft.AspNetCore.RateLimiting` (intégré).

**Spec :** document de conception https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW (plan, étape 3), `CLAUDE.md`, `docs/PROMPT.md` (profils et droits).

## Contraintes globales

- Tout ce qui vient de l'étape 2 reste vrai (3 décimales, rien en dur, secrets hors dépôt, paquets `10.*`).
- Rôles exacts : `gerant`, `employe`, `client` (chaînes en minuscules, constantes dans `Roles`).
- Les règles d'accès sont appliquées **dans l'API** (policies), jamais seulement dans l'interface.
- Mode simulation par défaut : aucun SMS ni WhatsApp réel n'est envoyé à cette étape.
- Numéros stockés au format E.164 tunisien : `+216` suivi de 8 chiffres.
- Interface en français, pensée d'abord pour le téléphone.

## Points de vigilance (testés dans les tâches)

1. **Formats de numéro** : `22 791 940`, `22791940`, `+216 22 791 940`, `0021622791940` donnent tous `+21622791940` ; `1234` ou `+33...` sont refusés (tâche 1).
2. **Code réutilisé ou expiré** : un code sert une seule fois et expire après 5 minutes (tâche 2).
3. **Force brute** : après 5 essais faux, le code est invalidé ; 3 demandes de code par numéro et par 10 minutes au maximum (tâche 2).
4. **Numéro inconnu** : la demande de code répond comme pour un numéro connu (pas de fuite de qui est inscrit), mais aucun code n'est créé (tâche 2).
5. **Employé sur une route du gérant** : `403`, et sans jeton : `401` (tâche 3).

---

### Tâche 1 : Numéro de téléphone tunisien

**Fichiers :**
- Créer : `src/AounAuto.Domain/Comptes/NumeroTelephone.cs`
- Test : `tests/AounAuto.Tests/Domain/NumeroTelephoneTests.cs`

**Interfaces :**
- Produit : `static bool NumeroTelephone.TryNormaliser(string? saisie, out string e164)` — enlève espaces, points et tirets ; accepte 8 chiffres, `216` + 8, `00216` + 8, `+216` + 8 ; renvoie `+216XXXXXXXX`.

- [ ] **Étape 1 : tests qui échouent** — `[Theory]` `Formats_acceptes` avec les 4 formats du point de vigilance 1 → `true` et `+21622791940` ; `[Theory]` `Formats_refuses` : `""`, `null`, `"1234"`, `"+33612345678"`, `"2279194a"` → `false`.
- [ ] **Étape 2 : lancer** `dotnet test --filter NumeroTelephone` → échec de compilation.
- [ ] **Étape 3 : écrire `TryNormaliser`.**
- [ ] **Étape 4 : lancer** → PASS.
- [ ] **Étape 5 : commit** — `Numéro de téléphone tunisien normalisé`

### Tâche 2 : Identity, code à usage unique et jeton JWT

**Fichiers :**
- Créer : `src/AounAuto.Domain/Comptes/Roles.cs`, `src/AounAuto.Domain/Comptes/CodeConnexion.cs`
- Créer : `src/AounAuto.Infrastructure/Comptes/Utilisateur.cs` (`IdentityUser<Guid>` + `string NomAffiche`), `src/AounAuto.Infrastructure/Comptes/ServiceConnexion.cs`, `src/AounAuto.Infrastructure/Comptes/EmetteurJeton.cs`, `src/AounAuto.Infrastructure/Comptes/InitialisationComptes.cs`
- Modifier : `AounAutoDbContext` (hérite de `IdentityDbContext<Utilisateur, IdentityRole<Guid>, Guid>`, `DbSet<CodeConnexion> CodesConnexion`), `DependencyInjection.cs`, nouvelle migration `Comptes`
- Créer : `src/AounAuto.Api/Comptes/AuthEndpoints.cs` ; modifier `Program.cs`
- Test : `tests/AounAuto.Tests/Api/AuthApiTests.cs`

**Interfaces :**
- Produit :
  - `static class Roles { const string Gerant = "gerant", Employe = "employe", Client = "client"; }`
  - `CodeConnexion { Guid Id; string Telephone; string CodeHache; DateTimeOffset ExpireLe; int Essais; bool Utilise; }` — haché en SHA-256 avec le téléphone comme sel.
  - `ServiceConnexion.DemanderCodeAsync(string telephoneE164, CancellationToken) → Task<string?>` : le code en clair (6 chiffres, `RandomNumberGenerator`) si l'utilisateur existe, sinon `null`.
  - `ServiceConnexion.VerifierCodeAsync(string telephoneE164, string code, CancellationToken) → Task<Utilisateur?>`.
  - `EmetteurJeton.Emettre(Utilisateur, IList<string> roles) → string` : JWT HS256, claims `sub`, `name` (= `NomAffiche`), `phone_number`, `role` ; durée `Jwt:DureeJours` (défaut 7) ; clé `Jwt:Cle` (≥ 32 octets, user-secrets).
  - `POST /api/auth/code` `{ telephone }` → `200 { message, codeSimulation }` ; `codeSimulation` n'est renseigné que si `Connexion:Simulation` vaut `true` (défaut en Development) et que le numéro est connu ; numéro invalide → `400`. Limiteur `code` : 3 requêtes / 10 min par numéro normalisé.
  - `POST /api/auth/connexion` `{ telephone, code }` → `200 { jeton, nom, roles }` ou `401`.
  - `GET /api/auth/moi` (authentifié) → `{ nom, telephone, roles }`.
  - `InitialisationComptes` : au démarrage, crée les 3 rôles et le gérant depuis `Comptes:TelephoneGerant` (user-secrets ; pour Oussama `+21622791940`, nom `Oussama`) s'il n'existe pas.

- [ ] **Étape 1 : tests qui échouent** (`AuthApiTests`, base Testcontainers, `ApiFactory` avec `Connexion:Simulation=true`, `Jwt:Cle` de test, `Comptes:TelephoneGerant=+21699000001`) —
  - `Gerant_recoit_code_puis_jeton` : `POST /api/auth/code {"telephone":"99 000 001"}` → `codeSimulation` de 6 chiffres ; `POST /api/auth/connexion` avec ce code → `jeton` non vide, `roles == ["gerant"]` ; `GET /api/auth/moi` avec ce jeton → `200`.
  - `Code_utilisable_une_seule_fois` : deuxième connexion avec le même code → `401`.
  - `Code_expire_apres_5_minutes` : `TimeProvider` remplacé par un `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`) avancé de 5 min 1 s → `401`.
  - `Cinq_essais_faux_invalident_le_code` : 5 codes faux puis le bon → `401`.
  - `Numero_inconnu_meme_reponse_sans_code` : `+21699999999` → `200`, `codeSimulation == null`, aucune ligne dans `CodesConnexion`.
  - `Numero_invalide_400` : `"1234"` → `400`.
  - `Quatrieme_demande_en_10_minutes_refusee` : 4 demandes → la 4e en `429`.
- [ ] **Étape 2 : lancer** `dotnet test --filter Auth` → échec.
- [ ] **Étape 3 : implémenter** les types, la migration `Comptes` (`dotnet ef migrations add Comptes ...`), les endpoints, l'initialisation ; `TimeProvider.System` enregistré en singleton et injecté partout où l'heure compte.
- [ ] **Étape 4 : lancer** `dotnet test` → PASS (toute la suite).
- [ ] **Étape 5 : commit** — `Connexion par téléphone : code simulé et jeton JWT`

### Tâche 3 : Droits du gérant sur le catalogue et les réglages

**Fichiers :**
- Modifier : `src/AounAuto.Api/Catalogue/CatalogueEndpoints.cs`, `src/AounAuto.Api/Garage/GarageEndpoints.cs`, `Program.cs` (policy `Gerant` = rôle `gerant`)
- Modifier : `src/AounAuto.Domain/Catalogue/OptionService.cs` (méthode `Modifier(string nom, decimal? prixFixe, decimal? pourcentage, bool actif)` avec les mêmes règles que `Creer`)
- Test : `tests/AounAuto.Tests/Api/CatalogueGerantApiTests.cs`, `tests/AounAuto.Tests/Domain/OptionServiceTests.cs` (cas `Modifier`)

**Interfaces :**
- Consomme : jeton de la tâche 2 (helper de test `ConnecterAsync(HttpClient, string telephone) → Task<string jeton>` dans `ApiFactory`).
- Produit (toutes sous policy `Gerant`) :
  - `GET /api/gerant/catalogue/services` → tous les services, actifs ou non (`ServiceGerantDto` = `ServiceDto` + `Actif`, `Ordre`, `EstForfait`).
  - `PUT /api/gerant/catalogue/services/{id}` `{ nom, dureeMinutes, prixTtc, actif, ordre }` → `204` ; prix négatif ou nom vide → `400` ; id inconnu → `404`.
  - `POST /api/gerant/catalogue/services` `{ categorie, nom, dureeMinutes, prixTtc, ordre }` → `201` + `Location`.
  - `GET /api/gerant/catalogue/options` et `PUT /api/gerant/catalogue/options/{id}` `{ nom, prixFixe, pourcentageSupplement, actif }` → `204`, `400` si prix fixe et pourcentage ensemble.
  - `GET /api/gerant/reglages` → tous les champs de `ReglagesGarage` ; `PUT /api/gerant/reglages` → `204` ; fermeture avant ouverture ou `NombrePostes < 1` → `400`.

- [ ] **Étape 1 : tests qui échouent** —
  - `Sans_jeton_401` sur `GET /api/gerant/reglages`.
  - `Employe_403` : utilisateur de test rôle `employe` créé dans le test → `403`.
  - `Gerant_modifie_prix_visible_publiquement` : `PUT` prix 38.500 sur l'Id 2 → `GET /api/catalogue/services` renvoie `38.500`.
  - `Gerant_desactive_service` : `actif=false` → absent de la liste publique, présent dans `GET /api/gerant/catalogue/services`.
  - `Prix_negatif_400`, `Option_prix_et_pourcentage_400`, `Fermeture_avant_ouverture_400`.
  - `OptionServiceTests.Modifier_refuse_prix_et_pourcentage`.
  (Chaque test qui modifie les données de départ les remet en état dans un `finally`.)
- [ ] **Étape 2 : lancer** `dotnet test --filter "Gerant|OptionService"` → échec.
- [ ] **Étape 3 : implémenter** les endpoints (groupe `/api/gerant` avec `.RequireAuthorization("Gerant")`).
- [ ] **Étape 4 : lancer** `dotnet test` → PASS.
- [ ] **Étape 5 : commit** — `Gérant : modification du catalogue et des réglages`

### Tâche 4 : Appli PWA du gérant

**Fichiers :**
- Créer : `src/AounAuto.UI/` (Razor Class Library : `Pages/Connexion.razor`, `Pages/Accueil.razor`, `Pages/Catalogue.razor`, `Pages/Reglages.razor`, `Mise en page/MiseEnPage.razor`, `Services/ClientApi.cs`, `Services/EtatConnexion.cs` (`AuthenticationStateProvider` lisant le jeton))
- Créer : `src/AounAuto.Web/` (`dotnet new blazorwasm --pwa`, référence `AounAuto.UI`, `wwwroot/manifest.webmanifest` : nom `Aoun Auto`, `short_name` `Aoun Auto`, `lang` `fr`, `display` `standalone`, couleurs du prototype, icônes 192 et 512)
- Modifier : `src/AounAuto.Api` (référence `AounAuto.Web`, `UseBlazorFrameworkFiles()`, `MapStaticAssets()`, `MapFallbackToFile("index.html")` après les routes `/api`)
- Test : `tests/AounAuto.Tests/Api/HebergementWebTests.cs`

**Interfaces :**
- Consomme : `/api/auth/*` (tâche 2), `/api/gerant/*` (tâche 3), `/api/catalogue/*` (étape 2).
- Produit : routes de l'appli `/connexion`, `/` (accueil), `/catalogue`, `/reglages` ; jeton gardé dans `localStorage` (clé `aoun.jeton`) ; déconnexion = suppression du jeton.

Comportement attendu :
- `/connexion` : champ téléphone → bouton « Recevoir le code » → champ code ; en simulation, le code s'affiche dans un bandeau « Mode test : votre code est 123456 ».
- Accueil : gérant → tuiles « Catalogue » et « Réglages » ; employé et client → « Bientôt disponible ».
- Catalogue : liste par catégorie, prix et durée modifiables en ligne, interrupteur actif ; options en dessous.
- Réglages : formulaire (nom, adresse, lien Maps, téléphone, horaires, jours de fermeture, nombre de postes, délai de relance).

- [ ] **Étape 1 : tests qui échouent** (`HebergementWebTests`) — `GET /` → `200` et `text/html` contenant `Aoun Auto` ; `GET /manifest.webmanifest` → `200` ; `GET /catalogue` (route de l'appli) → `200` html ; `GET /api/inconnu` → `404` (le fallback ne capture pas `/api`).
- [ ] **Étape 2 : lancer** `dotnet test --filter Hebergement` → échec.
- [ ] **Étape 3 : créer `AounAuto.UI` et `AounAuto.Web`**, brancher dans l'API.
- [ ] **Étape 4 : lancer** `dotnet test` → PASS.
- [ ] **Étape 5 : vérification à la main sur PC** — `dotnet run --project src/AounAuto.Api`, ouvrir l'appli, se connecter avec `+21622791940` (code affiché), changer le prix du lavage complet, recharger : le prix tient ; `/api/catalogue/services` le montre.
- [ ] **Étape 6 : commit et push** — `Appli PWA du gérant : connexion, catalogue, réglages`

### Tâche 5 : Tunnel HTTPS et installation sur l'iPhone (vérification d'Oussama)

**Fichiers :**
- Créer : `docs/developpement.md` (lancer la base, l'API, le tunnel ; installer l'appli sur iPhone)

- [ ] **Étape 1 :** installer l'outil `devtunnel` (`winget install Microsoft.devtunnel`), `devtunnel user login`, créer un tunnel persistant `devtunnel create aoun-auto --allow-anonymous`, `devtunnel port create aoun-auto -p 5280`, `devtunnel host aoun-auto`.
- [ ] **Étape 2 :** écrire `docs/developpement.md` avec ces commandes et les étapes iPhone : Safari → adresse du tunnel → Partager → « Sur l'écran d'accueil ».
- [ ] **Étape 3 (Oussama) :** l'appli s'installe sur l'iPhone, la connexion avec le code simulé fonctionne, le prix modifié sur l'iPhone apparaît sur le PC.
- [ ] **Étape 4 : commit et push** — `Guide de développement : tunnel HTTPS et installation iPhone`
