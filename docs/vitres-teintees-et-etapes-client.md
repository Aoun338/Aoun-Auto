# Vitres teintées et étapes montrées au client (26/12/2026)

Demande d'Oussama : ajouter les vitres teintées aux prestations et montrer les étapes de travail de chaque prestation, comme ProtectX et Sydney Detail Studio.

## Étapes montrées au client

- 5 à 7 étapes par prestation, en mots simples : `Domain/Catalogue/EtapesClient.cs`. Une formule dont le contenu diffère a son propre déroulé (lavage premium, detailing intérieur complet, polissage complet, diagnostic, vidange, plaquettes).
- C'est un résumé de la fiche de l'atelier (`EtapesTravail`, page `/etapes`), que l'équipe coche. Si une fiche change, relire ce résumé : ne rien promettre au client qui ne soit pas fait.
- API publique : `GET /api/prestations`, champ `etapes` sur la prestation et sur chaque formule.
- Site client : fiche publique `/prestations/{cle}`, sans connexion, et bloc « Comment on travaille » dans `/reserver`. Le bouton Réserver de la fiche ouvre `/reserver?prestation=…&formule=…`.

## Vitres teintées

Service « Vitres teintées arrière (vitres latérales arrière et lunette) », clé `vitres-teintees`, poste detailing, **masqué au départ**. La fiche et les étapes se lisent déjà ; la réservation s'ouvre quand l'admin l'active.

Pour l'ouvrir :

1. confirmer la règle tunisienne auprès de la police ou du ministère du Transport ;
2. Catalogue : saisir la durée, puis « Proposé ». Sans durée, la réservation bloque 60 minutes ;
3. Tarifs : remplir les prix par gabarit. D'ici là, l'appli affiche « Prix à confirmer ».

Règle tunisienne : aucun texte officiel n'a été lu. La presse ([Tuniscope, juin 2026](https://www.tuniscope.com/article/432940/actualites/tunisie/40-dinars-d-amende-et-carte-grise-saisie-attention-aux-vitres-occultees-094910)) cite 40 DT d'amende et la saisie de la carte grise pour les films non conformes. L'appli n'affiche donc aucun pourcentage, ne propose que l'arrière, et la fiche de l'atelier demande de vérifier la conformité avant de commencer.

Contrôle qualité : les points de lavage, d'intérieur et de peinture sont retirés pour cette prestation ; restent la remise au client, les vitres sans trace et l'absence d'humidité.

## Sources

- Pose : [Avery Dennison](https://graphics.averydennison.com/content/dam/averydennison/graphics/eu/fr/Instructional-Bulletins/window-films/TB%205.00%20Application%20Instructions%20for%20Avery%20Dennison%20Automotive%20Window%20Film%20FR.pdf) (environ 2 semaines sans ouvrir les vitres), [Hexis](https://hexis-graphics.com/documents/fichespose/document_fr/FPS_film_solaire_vehicule_FPP_francais.pdf) (3 jours). La durée à donner au client est celle du film posé.
- Présentation des étapes : [ProtectX](https://protectx.tn/), [Pitstop](https://pitstop-tunisie.com/services/lavage-detailing-auto/), [analyse des quatre sites](https://claude.ai/artifact/Jnr43FBAyRLoDvkfEE2aDU).
