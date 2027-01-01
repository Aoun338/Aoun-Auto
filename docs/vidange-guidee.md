# Vidange guidée

Demande d'Oussama (décembre 2026) : à la réception, saisir la marque, le modèle et le carburant ; montrer au technicien les litres, le type d'huile, les filtres MISFAT, les outils et les étapes une par une ; faire contrôler par un autre technicien pour éviter l'huile oubliée, le bouchon de carter mal serré et le joint non changé.

## Déroulé

1. **Réception** : la prestation « Vidange » ouvre le choix du moteur et des filtres à changer.
2. **Technicien** (`/poste/{id}`) : fiche du moteur et outils, puis une étape à l'écran. Il finit en notant les litres versés, l'huile, les filtres et le kilométrage. Le compte rendu de l'historique s'écrit tout seul.
3. **Contrôle** (`/qualite/{id}`) : bouchon, ancien joint, filtre, bidon, jauge. Ensuite seulement il démarre le moteur : voyant, fuites, niveau final.

Le garage n'a qu'un technicien pour l'instant (1er janvier 2027) : il fait lui-même le contrôle, avec la même liste. Quand un deuxième technicien arrive, l'admin active « Vidange contrôlée par un deuxième technicien » sur `/autonomie` : celui qui a coché une étape ne peut alors plus contrôler.

Le moteur ne démarre qu'au contrôle, parce qu'un moteur sans huile s'abîme en quelques secondes : un contrôle après le démarrage arriverait trop tard.

## Fiches et sources

202 fiches, toutes « à vérifier » tant qu'un responsable ne les a pas comparées au carnet. 30 viennent de la migration `VidangeGuidee` (`DonneesVidange.cs`), 172 de la migration `SourcesDesFiches` (`DonneesFichesSourcees.cs`), qui ajoute aussi les sources des 30 premières et corrige leurs litres. Une fiche vérifiée ou dont la quantité a été changée au garage n'est pas touchée.

Chaque quantité d'huile a au moins une source (`SourcesFiches`, lien cliquable dans l'appli) et un niveau :

| Niveau | Sens | Fiches |
|---|---|---|
| Constructeur | Notice ou document du constructeur pour cette voiture | 92 |
| Même moteur | Notice d'une autre voiture avec ce moteur : le carter peut différer | 78 |
| Non officiel | Vendeur de pièces, blog, forum | 24 |
| Vide | Les sources se contredisent, ou aucune n'est sûre ; la note le dit | 8 |

- Une notice passe avant les autres sites. Deux notices proches : la quantité la plus basse, à compléter à la jauge.
- Tant qu'une fiche n'est pas vérifiée, le technicien lit « environ X L, à confirmer à la jauge ».
- « relevée par findservicehistory.fr » : la valeur a été lue sur ce site, qui cite la notice, pas dans la notice elle-même.
- Volkswagen ne publie pas les litres : les valeurs viennent des notices Skoda et Seat. Mercedes publie les normes, pas les litres.
- Deuxième relevé (migration `FichesConfirmees`, `DonneesFichesConfirmees.cs`) : fiches techniques BMW (quantité de vidange officielle, toute la Série 3), auto-data.net, oils-finder.com et des guides. Une case vide se remplit seulement si deux sources sont d'accord ; deux sites d'accord restent « non officiel », car ils peuvent avoir copié la même base.
- Couples de serrage : bouchon sur 56 fiches, filtre sur 42, lus sur des guides ou des manuels d'atelier repris par des sites. Sources en désaccord = case vide (bouchon du 1.6 HDi : 25 ou 34 N·m). Le bouchon des BMW N20 dépend du carter (8 N·m en plastique, 25 N·m sinon) : c'est écrit dans « À savoir ». Le sens de serrage est dans la consigne des étapes.
- Filtres **MISFAT** (migration `FiltresMisfat`, `DonneesFiltresMisfat.cs`, 01/01/2027) : filtre à huile sur 176 fiches, à air sur 74, d'habitacle sur 81, à carburant sur 53. Source : le catalogue officiel, voiture par voiture (`https://misfat.com.tn/catalogue/index.php?cat=1-2-3-4&sousmodele=…&vehicule=…`), et ses correspondances (`correspondance.php?search=` avec une référence d'origine ou MANN). « Catalogue MISFAT » = la voiture elle-même ; « même moteur » = la page d'une autre voiture avec ce moteur, à comparer avec l'ancien filtre. Quand la référence change avec la date ou le code moteur, la case le dit (« Z691 (avant 09/2007) ou Z692 »).
- Sans filtre à huile (26 fiches) : MG (absent du catalogue), Série 3 G20, Classe C après 2018 et W206, Juke II, Micra V, Mégane III et IV dCi, Creta, Elantra, i20 II 1.4, Sportage V, Celerio, Jimny 1.5, D-Max, Fiesta VII, Sandero II 1.0 SCe, Caddy V.

Liste détaillée, portails des constructeurs et prix : https://claude.ai/artifact/4HS3mbbHATxUP4mXkvvSuK.

## Voiture sans fiche : recherche automatique

« Le moteur n'est pas dans la liste », puis marque, modèle, moteur, carburant, et « Chercher la fiche sur internet » (`RechercheFicheMoteur.cs`). Claude Haiku 5.5 cherche et lit les pages ; le code décide ensuite (`AssemblageFiche`) : une source officielle suffit, sinon deux sites doivent donner la même valeur, sinon la case reste vide. Un lien que l'IA n'a pas vraiment lu est écarté. La fiche créée reste « à vérifier » et sert aux voitures suivantes.

- Coût estimé : environ 0,05 $ par voiture, une seule fois. Pas encore mesuré avec une vraie clé.
- Demande la clé `Anthropic:CleApi` ; sans elle, le bouton est caché. Limite : 20 recherches par jour (`RecherchesFichesParJour`).

## Ajouter une marque

Page **Fiches de vidange** → « Ajouter un moteur ». Un moteur écrit à la main à la réception apparaît dans « Vidangés ici, sans fiche », avec ce que le technicien a versé.

## Repères des étapes

Page **Étapes de travail**, prestation vidange : `{huile}`, `{litres}`, `{filtre-huile}`, `{bouchon}`, `{couple-bouchon}`, `{joint}`, `{couvercle}` (cartouche seulement), `{filtre-visse}` (filtre vissé seulement), `{couple-filtre}`, `{outils}`, `{filtre-air}`, `{filtre-habitacle}`, `{filtre-carburant}` (cachés si non demandés).

## Choix à confirmer par Oussama

- Le moteur démarre au contrôle, pas avant.
- Écart de litres qui fait relire : 0,5 L.
- Seul l'admin modifie et vérifie les fiches.
- Aucun intervalle de prochaine vidange n'est proposé : le technicien l'écrit s'il le connaît.
