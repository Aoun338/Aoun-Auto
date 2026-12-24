# Relances d'entretien et planning automatique

Agents 5 et 7 de `PROMPT.md`. Dépend des comptes rendus de mécanique (`docs/autonomie-atelier.md`).

## Relances (`/relances`)

- **Échéance** d'un passage : la première des deux entre la date notée par le mécanicien et le kilométrage noté (converti en date d'après les relevés de la voiture). Si rien n'est noté : le rythme de la prestation, réglé par l'admin. Au départ, seule la vidange en a un (6 mois, hypothèse du projet à confirmer).
- Un rappel par voiture, une seule fois par échéance, 30 jours de repos par client. Rien si la voiture est au garage ou si un rendez-vous est déjà pris. Voiture vendue : le dernier propriétaire venu est prévenu (reconnue à la plaque).
- **Envoi** : à la main, ou chaque matin à 9 h si l'admin l'active (coupé au départ). L'envoi automatique ignore les retards de plus de 60 jours et les jours de fermeture. Notification du navigateur d'abord (gratuite), WhatsApp sinon.
- **Accord du client** : un rappel est traité comme un message marketing (lecture prudente des règles de Meta, qui ne citent pas ce cas). Il ne part donc qu'aux clients qui ont accepté les offres ; les autres sont à appeler.
- Le message propose un créneau libre, non réservé. « Réserver » crée une **demande** que le gérant valide ; « Autre jour » donne d'autres heures ; « STOP » désinscrit.

## Contrôle technique et assurance

- Les deux dates de fin se notent à la réception (« Nouvelle voiture », bloc Véhicule), facultatives. Elles sont gardées sur la voiture et reprises à la visite suivante. Une date passée est refusée.
- Le client reçoit **un** message par échéance, à 9 h, **15 jours avant** (délai choisi par nous, 1 à 60 jours, réglable sur `/relances`). Deux dates proches partent dans le même message. Envoi actif au départ, l'admin peut le couper.
- Accord : le comptoir demande au client s'il veut être prévenu, et ne note la date que dans ce cas. L'accord pour les offres n'est donc pas exigé. « STOP » arrête ces rappels (`Clients.RefuseRappels`) jusqu'à ce que le client redonne une nouvelle date.
- Voiture revenue avec un autre client : l'ancien propriétaire n'est plus prévenu.
- Notification d'abord, WhatsApp sinon (modèle `papiers_voiture`). Un envoi raté reste sur `/relances` et sur la page du matin.

## Planning (`/planning`)

- Chaque rendez-vous validé et chaque voiture à l'atelier va à une personne prévue ce jour-là, présente, qui connaît le poste. Priorité à celle prévue à ce poste, puis à la moins chargée. Jamais deux rendez-vous en même temps.
- Refait chaque minute sur 7 jours, et à l'ouverture de la page. Ce qui est décidé ne change que si la personne n'est plus disponible ; la raison s'affiche. Un choix fait à la main est gardé.
- Personne de disponible : alerte sur le planning et sur la page du matin.
- **Annuler** un rendez-vous n'envoie aucun message. Le créneau libéré affiche jusqu'à 4 clients à avancer : d'abord ceux à rappeler, puis les prochains rendez-vous. Le garage appelle, puis « Déplacer ici » envoie la nouvelle heure au client.
- Sans horaires remplis sur la page Personnel, rien n'est réparti.
- `/poste` montre « Pour vous » si le téléphone de la fiche du personnel est celui du compte.
