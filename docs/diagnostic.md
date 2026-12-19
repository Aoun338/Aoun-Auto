# Diagnostic IA (module détachable)

Assistant de diagnostic mécanique pour l'atelier. L'IA **propose des pistes à vérifier**, le mécanicien **mesure et confirme**.
Audit et cadrage : document « Diagnostic IA — audit Phase 0 », https://claude.ai/artifact/CWGpFhbCNNiLUX5WH9Y45C.

## Ce que fait le MVP

1. **Fiche véhicule par plaque** (`/diagnostic`). Il n'existe pas d'API officielle des plaques tunisiennes : le garage tient son propre registre.
   - Photo de la carte grise lue par l'IA : chaque champ lu est une **proposition à confirmer** ; la photo n'est **pas gardée** (nom et adresse du propriétaire).
   - VIN : format contrôlé (17 caractères, sans I, O, Q), le code constructeur propose la marque (à confirmer).
   - Formulaire complet (marque et modèle en listes, motorisation, énergie, boîte, 1re mise en circulation, VIN, code moteur, cylindrée, puissance fiscale), enregistré d'un coup et confirmé par la personne qui le remplit. Les valeurs lues sur la carte grise ou déduites du VIN apparaissent sous le champ (« Utiliser » / « Ignorer ») ; deux valeurs différentes restent visibles.
   - La série de la plaque (« 245 » dans 245 TU 1234) est montrée comme indice de période, jamais comme une date.
2. **Dossier de diagnostic** (`/diagnostic/{id}`) : plainte, kilométrage, faits (codes de la valise Autel, symptômes, mesures, résultats de tests, notes).
3. **Analyse** : le modèle reçoit un dossier de preuves (identité sans plaque ni VIN, faits, extraits sourcés de la base locale) et répond dans un format JSON imposé. Le **code vérifie** ensuite la réponse :
   - au plus 5 hypothèses, chacune marquée « Hypothèse technique : à confirmer par un test avant tout remplacement de pièce » ;
   - une valeur attendue sans source devient « Valeur constructeur à consulter » ;
   - une hypothèse sans preuve citée passe en « faible » ;
   - une conclusion est refusée tant qu'aucune mesure ni aucun résultat de test n'est saisi ;
   - avertissements de sécurité ajoutés par mots-clés (haute tension, airbag, carburant, freinage/direction, levage).
4. **Clôture** : « Confirmer la panne » exige une cause, au moins une mesure ou un test, et le symptôme disparu. Le cas confirmé entre dans la **base de connaissances** du garage. « Clore sans confirmation » ne l'alimente pas.
5. **Base de connaissances locale** (`/diagnostic/connaissances`), dans PostgreSQL (recherche plein texte en français) : 25 définitions génériques de codes OBD-II au départ, la documentation ajoutée **avec sa source**, les pannes confirmées. Les réponses de l'IA n'y entrent jamais. Une fiche fausse est invalidée, jamais effacée.
6. **Coûts** : chaque appel est inscrit au journal (`diagnostic.AppelsIA` : modèle, jetons, coût, durée, erreur). Plafond mensuel (`BudgetMensuelUsd`, 20 $ par défaut) : au-delà, les appels payants sont refusés. Limite de 30 appels IA par compte et par heure.

Pas d'OBD en direct, aucune commande envoyée au véhicule, aucune commande de pièce.

## Accès

Module « Diagnostic IA » sur la page **Accès des profils**. Départ : gérant et mécanicien ouverts, les autres fermés ; l'admin a tout.

## Choisir le modèle d'IA (`Diagnostic:Fournisseur`)

| Valeur | Coût | Où |
|---|---|---|
| `simulation` | 0 | Défaut du code, des tests et de la production tant qu'aucune IA n'est installée : démarche générique à partir des définitions de codes, carte grise non lue. |
| `ollama` | 0 (matériel) | **Réglé en développement** (`appsettings.Development.json`). Un seul modèle pour le texte et les photos : `gemma4:e4b` (`ModeleOllama`, `ModeleVisionOllama`). |
| `claude` | payant | Prêt, mais coupé : il faut du **crédit API** de la Console Anthropic (console.anthropic.com). Un abonnement claude.ai ne donne pas accès à l'API. `ModeleClaude` (défaut `claude-sonnet-5-5`) pour le raisonnement, `ModeleClaudeVision` (défaut `claude-haiku-5-5`) pour la carte grise. Clé : `Anthropic:CleApi` (la même que l'agent WhatsApp). |

### Installer Ollama sur le PC (gratuit)

```powershell
./docs/scripts/installer-ollama-diagnostic.ps1
```

Le script installe Ollama avec winget si besoin, télécharge `gemma4:e4b` (7 à 10 Go selon la version), puis fait un essai et affiche le temps de réponse. L'écran `/diagnostic` dit ensuite si Ollama répond et s'il manque un modèle (avec la commande `ollama pull` à taper).

Sans carte graphique, une analyse peut prendre une à plusieurs minutes (l'appli attend jusqu'à 5 minutes côté serveur, 6 côté navigateur). Un autre modèle se règle sans changer le code :

```powershell
dotnet user-secrets set "Diagnostic:ModeleOllama" "gemma4:e2b" -p src/AounAuto.Api   # plus petit et plus rapide, moins précis
```

Le VPS-1 (4 Go) est trop petit pour Ollama : en production, laisser `simulation`, ou passer à `claude` le jour où il y a du crédit API, ou pointer `Diagnostic:UrlOllama` vers une machine qui fait tourner Ollama.

### Passer à Claude plus tard

```powershell
dotnet user-secrets set "Anthropic:CleApi" "<clé créée sur console.anthropic.com>" -p src/AounAuto.Api
dotnet user-secrets set "Diagnostic:Fournisseur" "claude" -p src/AounAuto.Api
```

Sur le serveur : `DIAGNOSTIC_FOURNISSEUR=claude` et `ANTHROPIC_CLE_API` dans `.env`. Le plafond `BudgetMensuelUsd` (20 $) bloque les appels payants au-delà.

Tarifs utilisés pour le coût (`Diagnostic:Prix`, en $ par million de jetons, tarifs publiés par Anthropic au 03/11/2026) : Haiku 5.5 0,10 / 0,50 ; Sonnet 5.5 2 / 10 ; Opus 5.5 4 / 20.

## Depuis l'atelier

Sur une voiture du poste mécanique (pages Atelier et Mon poste), le bouton **Diagnostic** ouvre la fiche de la plaque (créée et liée au véhicule de l'atelier si elle n'existe pas) ; le dossier ouvert ensuite est lié au passage, et la plainte est pré-remplie avec les travaux notés à la réception.

## Banc de comparaison (préparé, coupé)

Rejoue un dossier **anonymisé** (sans plaque, VIN masqué, téléphones et e-mails retirés) sur d'autres modèles, par exemple des modèles chinois payants via une API compatible OpenAI ou gratuits via Ollama. Les réponses sont gardées à côté du dossier, **jamais montrées comme la réponse** ; le mécanicien les note de 1 à 5 une fois la panne connue.

```json
"Diagnostic": {
  "Comparaison": {
    "Actif": true,
    "Fournisseurs": [
      { "Nom": "local-qwen", "Type": "ollama", "Url": "http://localhost:11434", "Modele": "qwen2.5:14b" },
      { "Nom": "fournisseur-x", "Type": "openai", "Url": "https://api.exemple.com/v1", "Modele": "nom-du-modele",
        "CleApiConfig": "Comparaison:CleFournisseurX", "PrixEntree": 0, "PrixSortie": 0 }
    ]
  }
}
```

`CleApiConfig` est le **nom** du secret qui contient la clé, jamais la clé. Prix à remplir depuis la grille officielle de chaque fournisseur (rien d'inventé : 0 par défaut). Avant d'activer un fournisseur étranger, vérifier ses conditions (conservation, réutilisation des données).

## Architecture

- Projet `src/AounAuto.Diagnostic` : aucune référence aux autres projets ; l'API l'ajoute avec `AddDiagnostic` et `MapDiagnostic(politique)`.
- Tables dans le schéma PostgreSQL `diagnostic`, historique de migrations à part (`diagnostic.__HistoriqueMigrations`), aucune clé étrangère vers l'appli (liens par Guid : `VehiculeAtelierId`, `PassageAtelierId`).
- `GarageId` sur chaque table et filtre automatique : prêt pour plusieurs garages ; aujourd'hui un seul (`Diagnostic:GarageId`).
- Nouvelle migration du module :

```bash
dotnet ef migrations add NomDeLaMigration -p src/AounAuto.Diagnostic -s src/AounAuto.Api -c DiagnosticDbContext -o Donnees/Migrations
```

## Choix faits sans validation (à revoir)

- Base de connaissances en recherche plein texte PostgreSQL, sans base vectorielle (pgvector plus tard si besoin).
- La photo de carte grise n'est pas conservée.
- 25 définitions de codes génériques traduites par l'atelier (norme SAE J2012 / ISO 15031-6), sans cause ni valeur.
- Mots-clés de sécurité volontairement larges (« frein » déclenche l'avertissement même pour « freinage normal »).
- Plafond 20 $/mois et 30 appels/heure/compte : valeurs de départ.
