# Version téléphone du site client (29/12/2026)

Demande d'Oussama : « améliore bien la version mobile, c'est le plus utilisé ». Le site doit se comporter comme une application.

## Ce qui gênait

- Le bouton rond du chat cachait « Services », une partie de « Réserver », et du texte sur presque tous les écrans.
- Un visiteur n'avait pas de barre de navigation.
- Réservation : il fallait passer un demi-écran de titre avant la première prestation ; la formule à choisir apparaissait sous toute la grille, hors de vue ; les prestations pas encore en ligne étaient mélangées aux autres.
- Marque et modèle en suggestions de saisie (`datalist`), peu pratiques au doigt.
- Accueil connecté : grande photo avant la voiture en cours ; toucher son initiale déconnectait sans prévenir.
- Appli installée sur iPhone : logo et boutons du haut placés sous l'heure.
- Venir d'une fiche ou recharger la page à l'étape 3 cassait le bouton « retour ». Un visiteur qui touchait « Réserver » restait bloqué sur le chargement (même défaut que celui corrigé sur le PC le 29/12).

## Ce qui a changé

| Écran | Changement |
|---|---|
| Tous | Barre du bas (Accueil, Services ou Ma voiture, **Réserver**, Fidélité ou Compte, Aide), chat en plein écran, zones de l'iPhone respectées |
| Accueil public | Plus court, « Ouvert · ferme à 18 h » en haut, une carte ouvre la fiche de la prestation |
| Réservation | En-tête compact avec les numéros d'étapes, cartes tout de suite visibles, fiche en bas de l'écran (formule, options, étapes), « Pas encore en ligne » à part, listes de marques et modèles, jours à faire glisser, erreurs affichées dans la barre du bas |
| Connexion | Le code à 6 chiffres complet connecte sans autre appui |
| Accueil connecté, Ma voiture | État de la voiture en premier, relu toutes les 30 s et au retour sur l'appli |
| Compte | Feuille avec nom, numéro, installation, WhatsApp, déconnexion |
| Appli | Proposition d'installation (bouton sur Android, explication sur iPhone), page « Pas de connexion », écrans déjà vus affichés sans attente |

La fiche avec formule choisie mène directement au choix de la voiture (étape 2) ; le bouton « retour » ramène à la prestation.

## Limites

- Vérifié avec Chromium en 390 × 844 et 360 × 640, pas sur un vrai iPhone : clavier, zones de sécurité et geste de fermeture sont à essayer dans Safari.
- La connexion est toujours demandée avant la réservation. La demander seulement à la fin ferait sans doute perdre moins de clients, mais l'API des créneaux exige un client connecté.
