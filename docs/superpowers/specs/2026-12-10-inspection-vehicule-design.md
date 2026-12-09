# Inspection du véhicule à la réception — conception

## Intention

Oussama veut un état des lieux de chaque voiture au moment où elle entre à l'atelier, pour garder un historique : en cas de
contestation (« cette rayure n'était pas là »), le garage montre ce qui a été constaté et photographié avant les travaux.
Demande : « ajoute module inspection véhicule avant la réception pour avoir historique et go ». Il a dit « go » : les choix
ci-dessous sont ceux de Claude, annoncés dans le fil du projet, corrigeables.

## Objectifs

- À la réception, le comptoir (rôles gérant et employé) note sur le téléphone : kilométrage, niveau de carburant, dégâts
  par zone et par type, photos (12 au plus), objets laissés dans la voiture, remarque.
- L'inspection est attachée au passage, donc à la voiture : une page « historique du véhicule » liste tous ses passages
  avec leur inspection.
- Mobile d'abord, avec le thème de la refonte (PR 3).

## Non-objectifs (pour l'instant)

- Envoi de l'état des lieux au client sur WhatsApp (il faudrait un modèle validé par Meta).
- Signature du client sur l'écran.
- Inspection de sortie (à la remise des clés).

## Anti-objectifs

- Ralentir la réception : l'inspection n'est pas bloquante. Sans inspection, la carte affiche « Inspection à faire ».
- Perdre les photos : elles sont sur un volume Docker et entrent dans la sauvegarde quotidienne.
- Une preuve qu'on peut réécrire après coup : l'inspection n'est modifiable que tant que la voiture est « reçue » ou
  « en cours ». Dès qu'elle est « prête », elle est figée.

## Approches envisagées

1. **Photos sur disque, données en base (retenue).** Les données de l'inspection dans PostgreSQL, les photos dans un
   dossier du serveur (volume Docker `photos`). Simple, la base reste légère, la sauvegarde copie le dossier en plus.
2. Photos dans PostgreSQL (`bytea`). Une seule sauvegarde, mais la base grossit vite (300 Ko × 8 photos × 20 voitures
   par jour ≈ 1,4 Go par mois) et chaque sauvegarde complète devient lourde.
3. Stockage objet externe (S3, R2). Fiable mais payant et un compte de plus à gérer : inutile à ce volume.

## Conception

### Domaine (`AounAuto.Domain.Atelier`)

- `Inspection` : `Id`, `PassageId` (unique), `Kilometrage` (int?, 0 à 2 000 000), `Carburant` (`NiveauCarburant?` :
  Vide, Quart, Moitie, TroisQuarts, Plein), `ObjetsLaisses` (≤ 500), `Remarque` (≤ 1 000), `FaiteLe`, `FaitePar` (nom
  du compte), `Degats` (liste), `Photos` (liste).
- `Degat` : `Zone` (Avant, Arriere, CoteGauche, CoteDroit, Toit, Jantes, Vitres, Interieur), `Type` (Rayure, Bosse,
  Eclat, Fissure, Autre), `Note` (≤ 200). 30 dégâts au plus.
- `PhotoInspection` : `Id`, `InspectionId`, `Fichier` (nom généré), `Octets`, `AjouteeLe`.
- Règle `Inspection.Modifiable(EtapePassage)` : vrai pour Recue et EnCours.

### API (politique « Atelier »)

- `GET  /api/gerant/passages/{id}/inspection` → l'inspection (204 si aucune).
- `PUT  /api/gerant/passages/{id}/inspection` → crée ou remplace les champs et les dégâts ; 400 si la voiture est prête.
- `POST /api/gerant/passages/{id}/inspection/photos` (multipart, un fichier `photo`) → crée l'inspection si besoin ;
  refuse au-delà de 12 photos, au-delà de 2 Mo, ou si ce n'est pas un JPEG/PNG/WebP (vérifié sur les premiers octets).
- `DELETE /api/gerant/inspections/photos/{photoId}` → tant que modifiable.
- `GET  /api/gerant/inspections/photos/{photoId}` → l'image (avec le jeton, donc chargée par le client HTTP de l'appli).
- `GET  /api/gerant/vehicules/{id}/historique` → la voiture et tous ses passages, du plus récent au plus ancien, chacun
  avec son inspection.
- `PassageDto` gagne `VehiculeId` et `Inspectee`.

### Stockage des photos

`IStockagePhotos` (Infrastructure) avec une implémentation disque : dossier `Photos:Dossier` (par défaut
`<ContentRoot>/donnees/photos` en développement, `/home/app/photos` dans le conteneur). Les tests utilisent un dossier
temporaire. Le nom de fichier est un GUID : jamais le nom envoyé par le téléphone.

### Appli (Blazor)

- Atelier : chaque carte reçoit un bouton « Inspection » (avec la mention « à faire » si absente) et un lien
  « Historique ». Après « Enregistrer la voiture », l'appli ouvre directement l'inspection de la voiture créée.
- Page `/atelier/{passageId}/inspection` : kilométrage, carburant en 5 boutons, dégâts (choix de la zone puis du type,
  liste avec suppression), photos (appareil photo du téléphone, réduites dans le navigateur à 1600 px en JPEG avec
  `RequestImageFileAsync`, donc environ 200 à 400 Ko), objets laissés, remarque. En lecture seule si la voiture est prête.
- Page `/vehicules/{id}` : historique.

### Exploitation

- `docker-compose.prod.yml` : volume `photos:/home/app/photos`.
- `sauvegarde.sh` : archive du dossier photos à côté du dump ; `restaurer.sh` et `docs/mise-en-ligne.md` mis à jour.

## Laissé au développeur

Libellés exacts, mise en page fine dans le thème de la PR 3, messages d'erreur.

## Conflits probables

- Branche `espace-client` : nouvelle migration EF et `AounAutoDbContextModelSnapshot.cs` → conflit certain sur le
  snapshot ; il suffira de régénérer la migration de la branche fusionnée en second.
- `Atelier.razor`, `Contrats.cs`, `ClientApi.cs` : touchés aussi par la refonte ; cette branche part de la PR 3 donc
  sans conflit tant que la PR 3 ne change plus.
