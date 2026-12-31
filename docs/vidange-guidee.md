# Vidange guidée

Demande d'Oussama (décembre 2026) : à la réception, saisir la marque, le modèle et le carburant ; montrer au technicien les litres, le type d'huile, les filtres MISFAT, les outils et les étapes une par une ; faire contrôler par un autre technicien pour éviter l'huile oubliée, le bouchon de carter mal serré et le joint non changé.

## Déroulé

1. **Réception** : la prestation « Vidange » ouvre le choix du moteur et des filtres à changer.
2. **Technicien** (`/poste/{id}`) : fiche du moteur et outils, puis une étape à l'écran. Il finit en notant les litres versés, l'huile, les filtres et le kilométrage. Le compte rendu de l'historique s'écrit tout seul.
3. **Collègue** (`/qualite/{id}`) : bouchon, ancien joint, filtre, bidon, jauge. Ensuite seulement il démarre le moteur : voyant, fuites, niveau final.

Le moteur ne démarre qu'au contrôle, parce qu'un moteur sans huile s'abîme en quelques secondes : un contrôle après le démarrage arriverait trop tard.

## Fiches de départ

Dans `DonneesVidange.cs`, insérées une seule fois par la migration `VidangeGuidee`. Elles viennent de catalogues, manuels et guides publics, lus en décembre 2026, et ces sources se contredisent parfois. **Chaque fiche doit être comparée au carnet de la voiture** avant d'être marquée « vérifiée ». La page admin montre aussi les quantités vraiment versées au garage.

| Voitures | Reste à compléter |
|---|---|
| Dokker et Kangoo III Blue dCi, Clio IV et V essence, Sandero 1.0 | Litres (écart de 0,6 à 1,4 L entre sources) |
| Berlingo, Partner, Rifter K9 (1.5 BlueHDi) | Litres : deux carters (3,95 L ou 5,3 L). Nouvelle norme FPW9.55535/03 lue dans une source secondaire |
| Ancien Berlingo 1.9 D | Type d'huile |
| Caddy V, Golf 7 TDI, Sandero 1.0 | Référence du filtre à huile (Caddy V : presque tout) |
| Picanto III | Référence du filtre à huile (Z452 sur la génération d'avant) |
| 1.6 HDi | Serrage du bouchon : 25 ou 34 N·m selon les sources |

Une référence de filtre à air, d'habitacle ou de carburant non trouvée est écrite « référence à chercher ».

Sources principales : pages véhicule d'Oscaro (équivalences MISFAT), manuels Kia et Hyundai, bulletin MAHLE OX 787D (boîtier VW), rclio.com (serrages Renault), aidetechniqueauto.fr (Clio V TCe), plan d'entretien Peugeot BlueHDi 100, club auto-doc, mqb.pl, forums Peugeot et Citroën. Le catalogue officiel MISFAT (https://misfat.com.tn/catalogue/index.php?cat=1-2-3-4) fait foi ; il n'a pas pu être lu automatiquement.

## Ajouter une marque

Page **Fiches de vidange** → « Ajouter un moteur ». Un moteur écrit à la main à la réception apparaît dans « Vidangés ici, sans fiche », avec ce que le technicien a versé.

## Repères des étapes

Page **Étapes de travail**, prestation vidange : `{huile}`, `{litres}`, `{filtre-huile}`, `{bouchon}`, `{couple-bouchon}`, `{joint}`, `{couvercle}` (cartouche seulement), `{filtre-visse}` (filtre vissé seulement), `{couple-filtre}`, `{outils}`, `{filtre-air}`, `{filtre-habitacle}`, `{filtre-carburant}` (cachés si non demandés).

## Choix à confirmer par Oussama

- Le contrôleur démarre le moteur, pas le technicien.
- Écart de litres qui fait relire : 0,5 L.
- Seul l'admin modifie et vérifie les fiches.
- Aucun intervalle de prochaine vidange n'est proposé : le technicien l'écrit s'il le connaît.
