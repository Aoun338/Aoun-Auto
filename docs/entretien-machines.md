# Entretien des machines

But : aucun entretien oublié, même sans le patron, et une panne signalée en quelques secondes. Le calendrier et ses sources viennent du plan « Un lavage qui tourne sans le patron » (https://claude.ai/artifact/XPwJByBQyuwoAfwtj4uDBa, section « Les machines »).

## Ce que voit chacun

| Qui | Ce qu'il fait |
| --- | --- |
| Équipe (droit `machines`) | coche les gestes, note une mesure, signale une panne, dit quand la machine remarche |
| Admin | ajoute les machines, règle la fiche (deux techniciens, notice, garantie, prix) et le calendrier |
| Droit `achats-tous` | voit le coût des réparations |

## Calendrier de départ

Les fréquences sont un point de départ : la notice de chaque machine passe avant. Quand la source donne une plage, la plus courte est retenue.

| Machine | Équipe | Technicien |
| --- | --- | --- |
| Pompe du puits | pression chaque semaine | visite une fois par an |
| Nettoyeur haute pression | flexible chaque jour, huile chaque semaine, filtre à eau chaque mois | vidange et révision : 12 mois ou 3 000 voitures (500 h à 10 min par voiture) |
| Adoucisseur | sel chaque mois, préfiltre tous les 3 mois | visite une fois par an |
| Osmoseur | sels en sortie (20 mg/L au plus) et débit chaque mois | filtres tous les 3 mois |
| Déshuileur-désableur | niveau chaque mois | boues tous les 6 mois, hydrocarbures tous les 12 mois |
| Compresseur | purge et huile chaque jour | filtre à air et clapets une fois par an |
| Aspirateur | cuve et filtre chaque jour | |
| Cuves d'eau | niveau et couvercle chaque semaine | nettoyage tous les 6 mois |

Une même machine peut être ajoutée deux fois (« Osmoseur 2 »).

## Règles

- Geste de chaque jour : dans la liste de l'ouverture ou de la fermeture. Un jour oublié ne se rattrape pas ; en retard après 3 jours.
- Geste de la semaine : affiché la veille. Les autres : 7 jours avant. En retard dès le lendemain de l'échéance.
- L'échéance suivante part du jour où le geste est vraiment fait. Un jour de fermeture est sauté.
- Un geste compte une fois par jour. Son auteur ou l'admin peut l'annuler le jour même ; l'ancienne échéance revient.
- Une mesure hors limite est acceptée, signalée à la personne et montrée à l'admin.
- Tâche Hangfire quotidienne à 7 h 30 UTC (8 h 30 à Tunis) : un seul message avec les nouveaux retards.

## WhatsApp

Modèles à faire valider chez Meta (Utilitaire, français) : `machine_en_panne` et `entretien_en_retard`, textes dans [developpement.md](developpement.md), section 7. En attendant, tout se voit dans l'appli.

## Quand la PR 24 sera fusionnée

Relier les gestes quotidiens à sa page « Ouverture et fermeture » et envoyer l'alerte de panne aussi au remplaçant du patron (`AlerteResponsables`).
