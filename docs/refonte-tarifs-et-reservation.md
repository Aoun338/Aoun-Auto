# Tarifs par taille de véhicule et réservation : ce qui est fait, ce qui reste

Date : 09/12/2026. Branche `refonte-visuelle`. Conception : `docs/superpowers/specs/2026-12-09-refonte-visuelle-design.md`.

## Fait dans cette branche (phase 1)

### Base de données (migration `TarifsCategories`)

| Table / champ | Rôle |
|---|---|
| `CategoriesVehicule` (Id, Nom, Silhouette, Ordre, Actif) | Catégories configurables. Départ : Petite citadine, Compacte, Berline, SUV, Grand SUV / 4x4, Utilitaire. **Aucun prix.** |
| `ModelesVehicule` (Marque, Modele, CategorieVehiculeId, Photo) | Modèles de référence : Golf 8 → Compacte ; Série 3 et Classe C → Berline. |
| `TarifsServices` (ServiceId, CategorieVehiculeId, PrixTtc?, SurDevis) | Grille prestation × catégorie. **Vide au départ.** Pas de ligne = « Prix à confirmer ». |
| `Vehicules.CategorieVehiculeId?`, `Vehicules.ModeleVehiculeId?` | Taille du véhicule d'un client et modèle reconnu (photo). Champs facultatifs : rien ne casse pour les voitures existantes. |

### Règle de prix (domaine, `GrilleTarifaire.Calculer`, testée)

1. Service « sur devis » (ni forfait ni prix) → **Sur devis**.
2. Catégorie inconnue ou désactivée → **Prix à confirmer**.
3. Case avec prix → **ce prix** ; case « sur devis » → **Sur devis** ; pas de case → **Prix à confirmer**.

Le prix unique actuel d'un service (catalogue, utilisé par l'agent WhatsApp) **n'est jamais utilisé comme prix d'une catégorie** (décision d'Oussama du 09/12/2026).

### API (routes ajoutées, aucune route existante modifiée)

| Route | Accès | Rôle |
|---|---|---|
| `GET /api/tarifs/categories` | public | Catégories actives. |
| `GET /api/tarifs/modeles` | public | Modèles de référence avec photo. |
| `GET /api/tarifs/grille` | public | Grille complète (statut + prix par case), lavage et detailing. |
| `GET /api/tarifs/prix?serviceId=&categorieId=` | public | Prix calculé par le serveur pour une prestation et une catégorie. |
| `GET /api/gerant/tarifs` | admin | Grille, catégories désactivées comprises. |
| `PUT /api/gerant/tarifs/{serviceId}/{categorieId}` | admin | `{ prixTtc, surDevis }` : fixe un prix ou « sur devis ». |
| `DELETE /api/gerant/tarifs/{serviceId}/{categorieId}` | admin | Revient à « Prix à confirmer ». |
| `GET/POST/PUT /api/gerant/categories-vehicule` | admin | Lister, ajouter, renommer, réordonner, désactiver. |

Atelier : `POST /api/gerant/passages` accepte un champ facultatif `categorieVehiculeId` ; s'il manque, un modèle reconnu (« VW Golf 8 », « bmw serie 3 ») donne la catégorie. `GET /api/gerant/passages` renvoie en plus `categorieVehicule`, `silhouette`, `photo`.

### Écrans

Nouveau thème (DM Sans, ardoise nuit + rouge d'action, coins arrondis, cibles de 44 px, focus visible), accueil en tuiles, connexion avec photo, catalogue compact, atelier avec choix visuel de la taille et vignette du véhicule, page **Tarifs** (grille, une catégorie à la fois sur téléphone), page **Crédits photos**.

## Reste à faire (phase 2, après la PR `espace-client`)

Ces changements ont besoin des comptes clients (rôle `client`, politique `Client`, routes `/api/client/...`) construits dans `espace-client`. Ils n'enlèvent rien aux API existantes.

1. **Véhicules du client** : `GET /api/client/vehicules` (filtré par le client du jeton), `POST /api/client/vehicules` (immatriculation, modèle, catégorie), `PUT /api/client/vehicules/{id}` (catégorie et modèle seulement). Écran **Mes véhicules** (photo ou silhouette, catégorie).
2. **Prix pour un véhicule** : `GET /api/client/prix?serviceId=&vehiculeId=` qui lit la catégorie du véhicule **du client** (vérifie qu'il lui appartient) et applique `GrilleTarifaire`.
3. **Réservation** (décision d'Oussama : une demande que le gérant valide) :
   - `DemandeRdv` gagne `VehiculeId?`, `CategorieVehiculeId?`, `PrixAnnonceTtc?` et `StatutPrixAnnonce?` (copie du prix calculé au moment de la demande, pour que le gérant voie ce qui a été affiché) et `Origine` (WhatsApp ou Appli).
   - `GET /api/client/creneaux?serviceId=&jour=` réutilise `CalculCreneaux.Libres` ; `POST /api/client/reservations { vehiculeId, serviceId, debut }` crée la demande (`EnAttente`) et prévient le gérant comme une demande WhatsApp ; le serveur recalcule le prix, il n'accepte aucun prix envoyé par l'appli.
   - Écran en 4 étapes : véhicule → prestation (prix de la catégorie ou mention) → créneau → récapitulatif.
4. **Agent WhatsApp** : quand la grille sera remplie, lui donner le prix selon la catégorie (outil « prix pour un modèle ») au lieu du prix unique. À décider avec Oussama.
5. **Options par catégorie** (facultatif) : aujourd'hui une option a un prix fixe, un pourcentage ou « sur devis » ; l'option « Supplément SUV / 4x4 » devient inutile une fois la grille remplie (à désactiver dans Catalogue).
