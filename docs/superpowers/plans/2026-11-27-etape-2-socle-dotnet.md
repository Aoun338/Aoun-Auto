# Étape 2 — Socle .NET et base de données : plan d'implémentation

> **Pour les agents :** sous-skill requis : superpowers:subagent-driven-development (recommandé) ou superpowers:executing-plans, tâche par tâche. Les étapes utilisent des cases à cocher (`- [ ]`).

**Objectif :** une solution .NET 10 qui lit dans PostgreSQL le catalogue (services, options) et les infos du garage, et les expose en lecture par l'API, prête pour l'agent WhatsApp des étapes suivantes.

**Architecture :** monolithe modulaire en trois projets (`Domain`, `Infrastructure`, `Api`) plus un projet de tests. EF Core + Npgsql, données de départ versionnées dans les migrations (`HasData`). Endpoints en Minimal API, documentation OpenAPI affichée avec Scalar.

**Stack :** .NET 10, ASP.NET Core Minimal API, EF Core 10 + Npgsql, PostgreSQL 17 (Docker), xUnit, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`, `Scalar.AspNetCore`.

**Spec :** document « Aoun Auto — Conception et plan de l'étape 1 (WhatsApp d'abord) », https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW (section « Plan », étape 2), et `docs/PROMPT.md` (catalogue de départ).

## Contraintes globales

- .NET 10 (`net10.0`), C#, noms de domaine métier en français (`Service`, `Categorie`, `PrixTtc`), code commenté en français là où c'est utile.
- Montants en dinars tunisiens TTC, **3 décimales** : colonnes `numeric(10,3)`, type C# `decimal`.
- Aucun prix ni horaire en dur dans le code métier : tout vient de la base.
- Aucun secret dans le dépôt : chaîne de connexion dans les user-secrets (`dotnet user-secrets`), jamais dans `appsettings*.json`.
- Petits commits en français, sur la branche `etape-2-socle-dotnet`, jamais sur `main`.
- Les images Docker doivent exister en ARM64 (serveur Oracle Ampere à l'étape 7) : `postgres:17`.

## Points de vigilance (non couverts par la spec, testés dans les tâches)

1. **Prix à 3 décimales** : 0,500 DT doit ressortir `0.500`, pas `0.5` arrondi ni `0.50` (test en tâche 3).
2. **Prix « sur devis »** : un service sans prix sort `prixTtc: null`, jamais `0` — sinon l'agent annoncerait « 0 DT » (tâches 2 et 4).
3. **Service désactivé** : il ne doit jamais apparaître dans la liste publique (tâche 4).
4. **Base vide au premier lancement** : l'API applique les migrations au démarrage en développement et démarre sans erreur (tâche 3).
5. **Accents** : « Désodorisation », « Rénovation des phares » reviennent identiques depuis la base (tâche 3).

---

### Tâche 1 : Solution, PostgreSQL local et point de santé

**Fichiers :**
- Créer : `AounAuto.slnx`, `src/AounAuto.Domain/AounAuto.Domain.csproj`, `src/AounAuto.Infrastructure/AounAuto.Infrastructure.csproj`, `src/AounAuto.Api/AounAuto.Api.csproj`, `src/AounAuto.Api/Program.cs`, `tests/AounAuto.Tests/AounAuto.Tests.csproj`, `tests/AounAuto.Tests/Api/SanteTests.cs`
- Créer : `deploy/docker-compose.dev.yml`, `.gitignore` (modèle `dotnet new gitignore`), `Directory.Build.props` (`Nullable` activé, `TreatWarningsAsErrors` vrai, `LangVersion` latest)
- Modifier : `CLAUDE.md` (section « Cible technique » : priorité WhatsApp, hébergement Oracle Cloud Always Free ARM, IA Claude Haiku 5.5 en production et Ollama en développement, lien vers le document de conception)

**Interfaces :**
- Produit : `GET /sante` → `200` avec `{"statut":"ok"}` ; `public partial class Program` exposé pour `WebApplicationFactory<Program>`.
- Références : `Api` → `Infrastructure` → `Domain` ; `Tests` → `Api`.

- [ ] **Étape 1 : écrire le test qui échoue** — `SanteTests.Sante_repond_ok` : `GET /sante` avec `WebApplicationFactory<Program>` renvoie `200` et le corps JSON `statut == "ok"`.
- [ ] **Étape 2 : lancer le test**, `dotnet test --filter Sante` → échec de compilation (pas d'endpoint).
- [ ] **Étape 3 : mapper `GET /sante`** dans `Program.cs`.
- [ ] **Étape 4 : lancer le test** → PASS.
- [ ] **Étape 5 : PostgreSQL local** — `deploy/docker-compose.dev.yml` : service `postgres` (`postgres:17`), base `aounauto`, utilisateur `aoun`, mot de passe `${POSTGRES_PASSWORD:-aoun_dev}`, port `5432:5432`, volume nommé `aoun-pg`, `healthcheck` avec `pg_isready`. Vérifier : `docker compose -f deploy/docker-compose.dev.yml up -d` puis `docker compose -f deploy/docker-compose.dev.yml ps` → `healthy`.
- [ ] **Étape 6 : commit** — `git commit -m "Socle .NET 10 : solution, PostgreSQL local, point de santé"`

### Tâche 2 : Domaine — catalogue et réglages du garage

**Fichiers :**
- Créer : `src/AounAuto.Domain/Catalogue/Categorie.cs`, `src/AounAuto.Domain/Catalogue/Service.cs`, `src/AounAuto.Domain/Catalogue/OptionService.cs`, `src/AounAuto.Domain/Garage/ReglagesGarage.cs`
- Test : `tests/AounAuto.Tests/Domain/OptionServiceTests.cs`, `tests/AounAuto.Tests/Domain/ServiceTests.cs`

**Interfaces :**
- Produit :
  - `enum Categorie { Lavage = 1, Detailing = 2, Mecanique = 3 }`
  - `class Service { int Id; Categorie Categorie; string Nom; int? DureeMinutes; decimal? PrixTtc; bool EstForfait; bool Actif; int Ordre; bool EstSurDevis => PrixTtc is null; }`
  - `class OptionService { int Id; string Nom; decimal? PrixFixe; decimal? PourcentageSupplement; bool Actif; int Ordre; bool EstSurDevis => PrixFixe is null && PourcentageSupplement is null; }` — le nom évite le conflit avec `Microsoft.Extensions.Options`.
  - `static OptionService OptionService.Creer(string nom, decimal? prixFixe, decimal? pourcentage, int ordre)` : lève `ArgumentException` si `prixFixe` et `pourcentage` sont tous deux renseignés, ou si l'un est négatif.
  - `class ReglagesGarage { int Id; string Nom; string Adresse; string? LienGoogleMaps; string? Telephone; TimeOnly Ouverture; TimeOnly Fermeture; DayOfWeek[] JoursFermeture; int NombrePostes; decimal TauxTva; decimal TauxMainOeuvreHoraire; decimal MargePieces; int DelaiRelanceMinutes; }` — une seule ligne (`Id = 1`).

- [ ] **Étape 1 : tests qui échouent** —
  - `OptionServiceTests.Prix_fixe_et_pourcentage_ensemble_refuse` : `Creer("x", 10m, 20m, 1)` lève `ArgumentException`.
  - `OptionServiceTests.Sans_prix_ni_pourcentage_est_sur_devis` : `Creer("Traitement céramique", null, null, 4).EstSurDevis == true`.
  - `OptionServiceTests.Prix_negatif_refuse` : `Creer("x", -1m, null, 1)` lève `ArgumentException`.
  - `ServiceTests.Sans_prix_est_sur_devis` : `new Service { PrixTtc = null }.EstSurDevis == true`.
- [ ] **Étape 2 : lancer** `dotnet test --filter Domain` → échec de compilation.
- [ ] **Étape 3 : écrire les quatre types** ci-dessus.
- [ ] **Étape 4 : lancer** → PASS.
- [ ] **Étape 5 : commit** — `git commit -m "Domaine : services, options et réglages du garage"`

### Tâche 3 : Infrastructure — DbContext, données de départ et migration

**Fichiers :**
- Créer : `src/AounAuto.Infrastructure/Donnees/AounAutoDbContext.cs`, `src/AounAuto.Infrastructure/Donnees/Configurations/ServiceConfiguration.cs`, `.../OptionServiceConfiguration.cs`, `.../ReglagesGarageConfiguration.cs`, `src/AounAuto.Infrastructure/Donnees/DonneesDepart.cs`, `src/AounAuto.Infrastructure/DependencyInjection.cs`, `src/AounAuto.Infrastructure/Migrations/*` (générées)
- Test : `tests/AounAuto.Tests/Infrastructure/BaseDeTestFixture.cs`, `tests/AounAuto.Tests/Infrastructure/DonneesDepartTests.cs`

**Interfaces :**
- Consomme : les types de la tâche 2.
- Produit : `AounAutoDbContext` avec `DbSet<Service> Services`, `DbSet<OptionService> Options`, `DbSet<ReglagesGarage> Reglages` ; `IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)` ; `BaseDeTestFixture` (Testcontainers `postgres:17`, applique `Database.MigrateAsync()`, expose `ConnectionString`) réutilisée par la tâche 4.

Valeurs exactes de `DonneesDepart` (de `docs/PROMPT.md`, `Ordre` = ordre ci-dessous) :

| Id | Catégorie | Nom | Durée (min) | Prix TTC |
|---|---|---|---|---|
| 1 | Lavage | Lavage simple extérieur | 30 | 20.000 |
| 2 | Lavage | Lavage complet (intérieur + extérieur) | 60 | 35.000 |
| 3 | Lavage | Lavage premium (complet + cire + pneus brillants) | 90 | 60.000 |
| 4 | Detailing | Nettoyage intérieur approfondi | 120 | 120.000 |
| 5 | Detailing | Detailing intérieur complet (shampoing sièges, tapis, plastiques) | 180 | 180.000 |
| 6 | Detailing | Polissage 1 étape (brillance) | 240 | 300.000 |
| 7 | Detailing | Polissage complet (correction multi-étapes + protection) | 600 | 500.000 |
| 8 | Mecanique | Diagnostic | null | 30.000 |
| 9 | Mecanique | Vidange + filtres (main d'œuvre, hors pièces) | null | 40.000 |
| 10 | Mecanique | Plaquettes de frein (main d'œuvre) | null | 60.000 |
| 11 | Mecanique | Autres travaux | null | null (sur devis) |

Tous `EstForfait = true` sauf l'Id 11 ; tous `Actif = true`. Durées mécanique : à confirmer par Oussama (null pour l'instant).

| Id | Option | Prix fixe | Pourcentage |
|---|---|---|---|
| 1 | Désodorisation | 10.000 | — |
| 2 | Lavage moteur | 25.000 | — |
| 3 | Rénovation des phares | 60.000 | — |
| 4 | Traitement céramique | — (sur devis) | — |
| 5 | Cire de protection | 20.000 | — |
| 6 | Nettoyage siège bébé | 15.000 | — |
| 7 | Supplément SUV / 4x4 | — | 20 |
| 8 | Prise et retour du véhicule à domicile | — (sur devis) | — |

`ReglagesGarage` (Id 1) : Nom `Aoun Auto`, Adresse `À compléter`, LienGoogleMaps null, Téléphone null, Ouverture 08:00, Fermeture 18:00, JoursFermeture `[Sunday]`, NombrePostes 4, TauxTva 19, TauxMainOeuvreHoraire 35.000, MargePieces 30, DelaiRelanceMinutes 60.

- [ ] **Étape 1 : tests qui échouent** (`DonneesDepartTests`, base Testcontainers) —
  - `Onze_services_et_huit_options` : `Services.CountAsync() == 11`, `Options.CountAsync() == 8`.
  - `Prix_garde_trois_decimales` : enregistrer une option à `0.500m`, la relire dans un nouveau contexte → `0.500m` et `ToString(CultureInfo.InvariantCulture) == "0.500"`.
  - `Autres_travaux_est_sur_devis` : service Id 11 → `PrixTtc == null`.
  - `Accents_conserves` : option Id 1 → `Nom == "Désodorisation"`.
  - `Reglages_par_defaut` : `Reglages.SingleAsync()` → `Ouverture == new TimeOnly(8,0)`, `JoursFermeture` contient `DayOfWeek.Sunday`, `NombrePostes == 4`.
- [ ] **Étape 2 : lancer** `dotnet test --filter Infrastructure` (Docker Desktop démarré) → échec.
- [ ] **Étape 3 : écrire le DbContext et les configurations** — `HasPrecision(10, 3)` sur tous les `decimal`, `JoursFermeture` stocké en `integer[]`, `HasData` depuis `DonneesDepart`. `AddInfrastructure` enregistre `AddDbContext` avec `UseNpgsql`.
- [ ] **Étape 4 : générer la migration** — `dotnet ef migrations add Initial -p src/AounAuto.Infrastructure -s src/AounAuto.Api` (installer `dotnet-ef` si besoin : `dotnet tool install --global dotnet-ef`).
- [ ] **Étape 5 : lancer** → PASS.
- [ ] **Étape 6 : migration au démarrage en développement** — dans `Program.cs`, si `app.Environment.IsDevelopment()`, `await db.Database.MigrateAsync()`. Chaîne de connexion lue depuis `ConnectionStrings:AounAuto` ; la définir avec `dotnet user-secrets set "ConnectionStrings:AounAuto" "Host=localhost;Database=aounauto;Username=aoun;Password=aoun_dev" -p src/AounAuto.Api`. Vérifier : `docker compose ... down -v`, `up -d`, puis `dotnet run --project src/AounAuto.Api` démarre sans erreur et crée les tables.
- [ ] **Étape 7 : commit** — `git commit -m "Base PostgreSQL : catalogue et réglages de départ"`

### Tâche 4 : API en lecture — catalogue et infos du garage

**Fichiers :**
- Créer : `src/AounAuto.Api/Catalogue/CatalogueEndpoints.cs`, `src/AounAuto.Api/Garage/GarageEndpoints.cs`
- Modifier : `src/AounAuto.Api/Program.cs` (mapper les groupes, OpenAPI + Scalar en développement)
- Test : `tests/AounAuto.Tests/Api/CatalogueApiTests.cs`, `tests/AounAuto.Tests/Api/GarageApiTests.cs` (utilisent `BaseDeTestFixture` + `WebApplicationFactory<Program>` qui remplace la chaîne de connexion)

**Interfaces :**
- Consomme : `AounAutoDbContext` (tâche 3).
- Produit (contrat JSON utilisé par l'agent à l'étape 4, noms en camelCase) :
  - `GET /api/catalogue/services` → `ServiceDto[] { id, categorie ("Lavage"|"Detailing"|"Mecanique"), nom, dureeMinutes, prixTtc, surDevis }`, services actifs seulement, triés par `categorie` puis `ordre`.
  - `GET /api/catalogue/options` → `OptionDto[] { id, nom, prixFixe, pourcentageSupplement, surDevis }`, actives seulement, triées par `ordre`.
  - `GET /api/garage` → `GarageDto { nom, adresse, lienGoogleMaps, telephone, ouverture ("08:00"), fermeture ("18:00"), joursFermeture (["Dimanche"]) }` — jours en français ; pas de taux internes (TVA, marge) dans cette réponse publique.
  - Enums sérialisés en texte (`JsonStringEnumConverter`).

- [ ] **Étape 1 : tests qui échouent** —
  - `Services_actifs_tries` : 11 éléments, le premier est `"Lavage simple extérieur"` avec `prixTtc == 20.000`.
  - `Service_desactive_absent` : passer l'Id 1 à `Actif = false` en base → absent de la réponse, 10 éléments.
  - `Sur_devis_renvoie_null_pas_zero` : l'élément `"Autres travaux"` a `prixTtc` à `null` (JSON `null`, vérifié sur le texte brut) et `surDevis == true`.
  - `Options_supplement_suv_en_pourcentage` : `"Supplément SUV / 4x4"` → `prixFixe == null`, `pourcentageSupplement == 20`.
  - `Garage_horaires_et_fermeture` : `ouverture == "08:00"`, `fermeture == "18:00"`, `joursFermeture == ["Dimanche"]`, et le JSON ne contient pas `tauxTva`.
- [ ] **Étape 2 : lancer** `dotnet test --filter Api` → échec.
- [ ] **Étape 3 : écrire les endpoints et les DTO** (`record`) ; projection EF Core directe vers les DTO (`Select`), `AsNoTracking()`.
- [ ] **Étape 4 : lancer** `dotnet test` (toute la suite) → PASS.
- [ ] **Étape 5 : vérification à la main (le test d'Oussama)** — `docker compose -f deploy/docker-compose.dev.yml up -d`, `dotnet run --project src/AounAuto.Api`, ouvrir `https://localhost:<port>/scalar` : les trois routes renvoient le catalogue et les infos du garage. Modifier un prix directement en base (`docker exec -it <conteneur> psql -U aoun aounauto -c "update \"Services\" set \"PrixTtc\"=38 where \"Id\"=2;"`), rappeler la route : le nouveau prix s'affiche.
- [ ] **Étape 6 : commit et push** — `git commit -m "API en lecture : catalogue et infos du garage"` puis `git push -u origin etape-2-socle-dotnet`.
