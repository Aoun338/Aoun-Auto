# Refonte visuelle, photos de véhicules et tarifs par catégorie — conception

Date : 09/12/2026. Branche : `refonte-visuelle` (partie de `caisse-journaliere`, à recaler sur `espace-client` quand sa PR sera ouverte).

## Intention

Oussama trouve l'appli « moche ». Il veut une appli professionnelle et commercialement exploitable : une vraie identité premium (detailing), des photos de voitures, et une règle métier qu'elle n'a pas encore : **le prix dépend de la prestation et de la taille du véhicule**. La réservation par le client doit être particulièrement soignée.

## Audit de l'existant (captures « avant », 390 px)

- Thème MudBlazor par défaut (bleu pétrole `#0a6a86`, Roboto, fond gris `#eef2f4`) : rien ne dit « detailing premium ».
- Accueil admin : 7 cartes identiques, chacune avec un gros bouton « OUVRIR » en capitales. Aucune hiérarchie, pas d'icône, il faut faire défiler 3 écrans.
- Catalogue : un formulaire complet par service, empilé (≈ 8 000 px de haut sur téléphone). Bouton « ENREGISTRER » par carte, capitales partout.
- Barre du haut : nom en texte, pas de logo, pas de repère de section.
- Boutons en capitales (défaut MudBlazor) : moins lisibles, ton « admin ».
- Aucune image ; aucune notion de type de véhicule ; le prix est unique par service, plus une option « Supplément SUV / 4x4 +20 % ».

## Direction artistique (guidée par UI UX Pro Max 2.15.0)

Recherches faites : `--design-system "premium car detailing booking service mobile"`, `--domain color "automotive premium dark luxury"`, `--domain product "booking appointment service"`, `--domain typography "premium automotive modern sans"`.

- **Palette** « Automotive / Car Dealership » du skill (« premium dark + action red »), adaptée :
  - Primaire `#1E293B` (ardoise nuit), secondaire `#334155`, fond `#F8FAFC`, cartes `#FFFFFF`, texte `#0F172A`, texte secondaire `#475569`, bordures `#E2E8F0`.
  - Accent action `#DC2626` réservé aux appels à l'action du client (Réserver) — un seul accent par écran.
  - Barre du haut sombre `#0F172A`. Succès `#15803D`, avertissement `#B45309`, erreur `#B91C1C` (contraste ≥ 4,5:1 sur blanc).
- **Typographie** : DM Sans (titres et texte, « Premium Sans » du skill), une seule famille, 400/500/700. Texte de base 16 px, interligne 1,5. Pas de capitales automatiques sur les boutons.
- **Style** : Soft UI + Flat (recommandation « Booking & Appointment ») ; rayons 14 px, ombres très légères, beaucoup d'air. Le « Motion-Driven » proposé par le design system est écarté pour l'appli de travail : seulement des micro-transitions 150–250 ms et `prefers-reduced-motion` respecté.
- **Règles d'accessibilité** (priorités 1–2 du skill) : cibles ≥ 44 px, focus visible, étiquettes visibles sur les champs, icônes SVG (Material) avec `aria-label`, texte alternatif sur chaque photo, pas d'information portée par la couleur seule.
- **Responsive** : téléphone d'abord (375–430 px), puis 768 et 1024 (grilles à 2 et 3 colonnes).

## Photos de véhicules

- Trois photos de référence, choisies sur Wikimedia Commons, licences vérifiées :
  - BMW Série 3 (G20), « 2019 BMW 318d SE Automatic 2.0 Front », Vauxford, CC BY-SA 4.0.
  - Mercedes-Benz Classe C (W206), « Mercedes-Benz W206 IMG 5796 », Alexander Migl, CC BY-SA 4.0.
  - Volkswagen Golf 8, « 2024 Volkswagen Golf R-Line TSI … Grey … Front », Harvey Bold, CC0.
- Modifications : **plaques floutées** (règle de la fiche marque : pas de plaques sans accord), recadrage aucun, conversion WebP 480 et 960 px (20–110 Ko). Les versions modifiées des photos CC BY-SA restent sous CC BY-SA 4.0.
- Page **Crédits photos** (`/credits-photos`) : auteur, lien vers la source, licence, « plaque floutée ». Chaque photo porte la mention discrète « Photo d'illustration » : ce ne sont pas des voitures de clients.
- Solution de remplacement : si un modèle n'a pas de photo (ou si l'image ne charge pas), on affiche une **silhouette SVG de la catégorie** (citadine, compacte, berline, SUV, grand SUV, utilitaire), jamais une image cassée.

## Catégories de véhicules (configurables)

- Table `CategorieVehicule` : `Id`, `Nom`, `Ordre`, `Actif`, `Silhouette` (clé de l'illustration SVG). Données de départ : Petite citadine, Compacte, Berline, SUV, Grand SUV / 4x4, Utilitaire. L'admin renomme, réordonne, désactive et **ajoute** des catégories (page Tarifs).
- Table `ModeleVehicule` (modèles de référence) : `Marque`, `Modele`, `CategorieVehiculeId`, `Photo` (chemin, optionnel). Départ : Golf 8 → Compacte, Série 3 → Berline, Classe C → Berline. La classification vit en base, jamais dans les composants.
- `Vehicule` gagne `CategorieVehiculeId` (nullable) et `ModeleVehiculeId` (nullable). À l'atelier, le comptoir choisit la catégorie (proposée automatiquement si le modèle saisi est reconnu).

## Grille tarifaire prestation × catégorie

- Table `TarifService` : `ServiceId`, `CategorieVehiculeId`, `PrixTtc` (decimal?, 3 décimales), `SurDevis` (bool). Clé unique (service, catégorie).
- **Aucun prix créé** : la grille démarre vide. Règle de lecture (`GrilleTarifaire.Prix`, domaine, testée) :
  1. cellule avec prix → **prix** ;
  2. cellule « sur devis », ou service sur devis → **Sur devis** ;
  3. pas de cellule, ou catégorie du véhicule inconnue → **Prix à confirmer**.
- Les prix uniques actuels du catalogue (20 à 500 DT) ne sont **pas** recopiés dans la grille. Ce qu'on en fait est la question 1 posée à Oussama ; par défaut ils restent pour l'agent WhatsApp et l'écran Catalogue.
- Options : inchangées dans cette version (prix fixe, pourcentage ou sur devis) ; l'option « Supplément SUV / 4x4 » devient inutile quand la grille est remplie (à désactiver par l'admin, pas par le code).
- **Le backend calcule** : `GET /api/tarifs?serviceId=&categorieId=` (public, comme le catalogue) et `GET /api/tarifs/grille`. Le frontend affiche ce qu'il reçoit, n'additionne rien.
- Admin : page **Tarifs** (`/tarifs`) — un tableau prestation × catégorie, chaque cellule éditable (prix, « sur devis », vide = à confirmer), enregistrement par cellule ; gestion des catégories. API `PUT /api/gerant/tarifs/{serviceId}/{categorieId}`, `DELETE` (revenir à « à confirmer »), `POST/PUT /api/gerant/categories-vehicule`.

## Réservation par le client (phase 2, après `espace-client`)

Dépend des comptes clients (politique `Client`, `/api/client/...`) construits dans `espace-client`, et de la réponse d'Oussama à la question 2.

Parcours, téléphone d'abord, une étape par écran avec une barre de progression :
1. **Ton véhicule** : ses voitures (photo ou silhouette, plaque, catégorie) ou « Ajouter » → choix visuel de la catégorie (cartes avec silhouette, exemples « Golf 8 », « Série 3 / Classe C »).
2. **Ta prestation** : cartes par famille (Lavage, Detailing) ; chaque carte montre le prix **pour la catégorie choisie** renvoyé par l'API, ou « Prix à confirmer » / « Sur devis ». Bandeau : « Le prix dépend de la taille de ton véhicule. »
3. **Ton créneau** : jours puis heures libres (calcul de créneaux existant).
4. **Récapitulatif** : véhicule, prestation, prix (ou mention), créneau → « Envoyer la demande ». Elle arrive chez le gérant comme une demande WhatsApp (`DemandeRdv`), avec `VehiculeId`, `CategorieVehiculeId` et le prix calculé au moment de la demande (`PrixAnnonceTtc`, nullable).
- **Mes véhicules** (`/mes-vehicules`) : liste avec photo/silhouette et catégorie, ajout et modification de la catégorie.

## Non-objectifs

- Paiement en ligne, options choisies par le client à la réservation (affichées seulement), prix d'options par catégorie.
- Appli MAUI, mode sombre (préparé par les jetons de couleur, pas livré).

## Anti-objectifs

- Un prix inventé apparaît quelque part (données de départ, tests d'interface, captures).
- Une photo d'illustration est présentée comme la voiture d'un client, ou une plaque lisible est publiée.
- Le prix affiché vient d'un calcul du navigateur et pas de l'API.
- Les API existantes changent de forme (catalogue, atelier, rendez-vous) : on n'ajoute que des champs optionnels et des routes.

## Tests

- Domaine (xUnit, sans base) : `GrilleTarifaire` (prix, sur devis, à confirmer, catégorie inconnue, catégorie inactive), validation des prix (négatif refusé, 3 décimales).
- API (base Docker comme les autres) : grille publique vide = tout « à confirmer » ; gérant fixe une cellule → visible ; employé 403 ; ajout de catégorie ; atelier accepte une catégorie et la renvoie.
- Captures avant/après avec Playwright (390 px).
