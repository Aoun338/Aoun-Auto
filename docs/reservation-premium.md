# Écran de réservation premium (19/12/2026)

Page `/reserver` du front client (Next.js). Parcours en 5 étapes : prestation → véhicule → date et heure → coordonnées → confirmation.

## Règles

- Prestations, formules, options, durées et prix viennent de l'API (`/api/prestations`). Rien n'est écrit en dur dans le front.
- Avant de connaître la voiture : « Prix selon véhicule » (sauf « Sur devis »). Après : prix de la grille du gabarit, sinon « Prix à confirmer ».
- La catégorie (gabarit) est **déduite** du modèle (liste `ModelesVehicule`) ; le client ne la choisit pas. Modèle inconnu : « À confirmer par le garage ».
- Créneaux réels : `/api/client/disponibilites` (calendrier) et `/api/client/creneaux` (heures). Un créneau pris pendant la saisie renvoie 409 : retour au choix du créneau.
- WhatsApp = numéro du compte, vérifié par le code de connexion. « Téléphone » = autre numéro pour appeler le client (facultatif, stocké sur la demande).
- Nouvelles données de la demande (`RendezVous`) : `AnneeVehicule`, `Immatriculation`, `TelephoneContact`, `Commentaire` (migration `ReservationComplements`). Le gérant les voit sur la page Rendez-vous.
- Après l'envoi : « Demande envoyée, en attente de validation du garage ». Jamais « confirmé » avant la validation du gérant.

## Retouches du 19/12/2026 (d'après les visuels d'Oussama)

- Ordinateur : inchangé. Téléphone : en-tête avec la photo du studio fournie par Oussama (`img/reservation/fond-mobile.webp`, sans flou à sa demande ; on y voit les marques RUPES et Bigfoot), cartes de prestation au style des visuels (titre sur la photo, icône rouge, flèche dans un rond rouge), vitrine « Modèles reconnus » (Mercedes Classe C, BMW Série 3) qui remplit marque et modèle d'un geste.
- Catalogue (choix d'Oussama) : Lavage complet → **Lavage Premium**, Lavage intérieur → **Nettoyage intérieur**, Protection carrosserie → **Protection céramique** ; nouvelle prestation **Rénovation des phares** (service n° 12, migration `PrestationRenovationPhares`, **masqué** au départ). Pour l'ouvrir : Catalogue → saisir la durée, vérifier le prix, « Proposé », puis masquer l'option « Rénovation des phares » ; la grille de prix par gabarit reste à remplir dans Tarifs.

## Photo de fond

Fichier : `front-client/public/img/reservation/fond-studio.webp` (1600 × 900, WebP). Si elle ne charge pas, le dégradé noir et rouge reste seul.

Le fichier actuel est un montage provisoire de la photo BMW Série 3 sous licence (crédit sur `/credits`). Pour mettre la photo de studio souhaitée, générer une image avec le prompt ci-dessous, l'exporter en WebP 1600 × 900 (moins de 200 Ko), la déposer **au même chemin**, puis mettre à jour la ligne « Fond de la réservation » de `/credits`.

> Ultra-realistic luxury automotive photography, black BMW 3 Series inside a premium professional detailing studio, glossy black paint reflecting elegant red LED light strips, dark cinematic garage, professional detailing environment, polished concrete floor, subtle reflections, dramatic lighting, sophisticated black and red atmosphere, photorealistic, premium commercial advertising photography, wide horizontal composition, no text, no logos, no watermark.

Attention : une image qui montre une BMW reconnaissable reste une « photo d'illustration » ; pas de logo ni de plaque lisible.
