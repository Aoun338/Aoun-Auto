# Le garage sans le gérant : étapes, contrôle, historique, remplaçant

Demande d'Oussama (23/12/2026) : que le travail continue quand il est absent. Pour chaque prestation, la liste des étapes que le technicien coche une par une ; la même chose pour la qualité ; en mécanique, chaque passage gardé dans l'historique de la voiture.

## Le parcours d'une voiture

1. **Commencer** : le poste ouvre la fiche (`/poste/{id}`). La méthode de la prestation est recopiée sur la voiture ; la changer ensuite ne touche pas les voitures commencées.
2. **Cocher** : une étape à la fois, avec le nom et l'heure. En mécanique, pas de bouton « tout cocher » ; au lavage et au detailing, voir plus bas. « N/A » demande une raison. Une étape de sécurité (couple de serrage, niveau d'huile, freins) ne peut pas être « N/A » : si elle est impossible, le poste signale un blocage.
3. **Compte rendu** (mécanique) : kilométrage et travaux faits obligatoires ; constat, pièces, « à faire plus tard » et prochain entretien facultatifs. Un compteur plus bas que la dernière fois demande une confirmation.
4. **Contrôle** : l'envoi est refusé tant qu'il manque une étape ou le compte rendu. Le contrôleur répond à chaque point ; le bouton « Tout conforme » a été retiré. Un point peut être exclu de certaines prestations.
5. **Prête** : refusée sans contrôle réussi. Un responsable (admin, gérant ou remplaçant) peut passer outre avec un motif, gardé dans l'historique.

## L'écran du lavagiste : aider, pas ralentir

Retour d'Oussama (23/12/2026) : la première version, un appui par étape sur une longue page, n'était pas pratique. L'appli doit aider l'employé à être parfait, sans le freiner. Ce que disent les sources, et ce qu'on en a fait :

| Constat | Dans l'appli |
|---|---|
| Une liste sert à une pause, avec 5 à 9 points ; au-delà de 60 à 90 secondes, on saute des étapes ([Shortform, résumé de *The Checklist Manifesto*](https://www.shortform.com/blog/?p=5451)) | Lavage et detailing : la personne travaille, puis relit et confirme un moment entier (avant, extérieur, intérieur). Lavage complet : 5 appuis au lieu de 20 |
| Quand l'ordre ou le risque compte, on coche en faisant (même source) | Les étapes de sécurité se cochent une par une, la mécanique aussi |
| Partir du travail réel et des gestes possibles ([AHRQ PSNet](https://psnet.ahrq.gov/perspective/what-makes-good-checklist)) | Gros bouton, protection contre le double appui, aide cachée tant qu'on ne la demande pas |
| Une liste trop longue ou sans utilité pour celui qui la remplit est cochée sans être lue ; il faut un retour positif ([Aubrey Daniels](https://aubreydaniels.com/blog/preventing-pencil-whipping-of-safety-checklists)) | « Dernier regard » : les 3 points que le contrôle renvoie le plus à ce poste (2 fois ou plus en 60 jours), et les voitures réussies du premier coup |
| Surveiller par l'outil augmente un peu le stress et n'améliore pas la performance ([Siegel, König et Lazar, 2022](https://scidok.sulb.uni-saarland.de/bitstream/20.500.11880/34042/1/1-s2.0-S2451958822000616-main.pdf)) | Ni chronomètre ni classement ; chacun voit seulement ses propres réussites |

Pas de photo obligatoire : le contrôleur voit déjà chaque voiture. L'admin peut revenir à un appui par étape sur `/autonomie` (réglage `ValiderParBloc`).

## Quand quelque chose coince

- **« Je suis bloqué »** : alerte WhatsApp `blocage_atelier` aux gérants, à l'admin et au remplaçant ; réponse dans la page Atelier, affichée sur la fiche du poste. Un blocage passe en tête de la page du matin.
- **Ouverture et fermeture** (`/routines`) : liste à cocher chaque jour, modifiable par l'admin.
- **Absence** (page `/autonomie`) : un compte de l'équipe reçoit les accès du gérant et les alertes, 60 jours au plus. Tout s'arrête seul. Option, décochée au départ : accepter une demande de rendez-vous restée sans réponse après le délai de relance (le créneau est déjà réservé).
- **Restent à l'admin seul** : tarifs, catalogue, offres, comptes, corrections de caisse, annulation d'un paiement.

## Suivi à distance

`/autonomie` montre ce qui bloque maintenant (blocage, voiture en retard ou pas commencée, contrôle ou rendez-vous en attente depuis 30 min, ouverture ou fermeture incomplète), si l'équipe est prête pour une absence, et les écarts des 7 derniers jours : voiture prête sans contrôle, même personne au travail et au contrôle, 6 étapes ou plus cochées en moins de 2 minutes. Ces écarts sont des signaux, jamais des blocages.

## Historique

Par plaque, sans tenir compte des espaces, même si la voiture a changé de propriétaire : travaux, compte rendu, étapes et qui les a cochées, contrôle, produits, blocages. Recherche sur `/vehicules`. Le poste voit l'historique sans nom, téléphone ni montant.

## Réglages

`EtapesObligatoires` et `ControleQualiteObligatoire` sont actifs au départ (la migration les active) ; l'admin les coupe sur `/autonomie`. Les méthodes se modifient sur `/etapes`. « Autres travaux » suit la méthode générale de la mécanique.

## Modèle WhatsApp à faire valider chez Meta

`blocage_atelier`, catégorie Utilité, français : « Blocage à l'atelier, voiture {{1}} : {{2}}. Ouvrez l'appli pour répondre. » Tant qu'il n'est pas validé, le blocage reste visible dans l'appli (page du matin, Atelier, suivi).

## Les listes, prestation par prestation

Demande d'Oussama (23/12/2026) : des listes « comme un lavagiste pro et detailing », pour toutes les prestations. Elles sont dans `DonneesTravail.cs`, posées une seule fois par la migration `MethodesProfessionnelles` ; l'admin les modifie ensuite sur `/etapes`. Cette migration remplace les étapes de départ (même modifiées), garde les étapes ajoutées à la main et ne touche pas les voitures commencées.

- Le libellé dit quoi faire, la consigne (bouton « Aide ») donne l'outil, le geste et le piège. 10 étapes au plus par moment.
- Seule « Autres travaux » suit la méthode générale de la mécanique : le travail change à chaque voiture.
- **Sièges chauffants ou à airbag** : ils se repèrent avant tout nettoyage intérieur de detailing. Le manuel [SEAT Alhambra](https://www.manualslib.com/manual/1239423/Seat-Alhambra.html?page=260) interdit de les mouiller et interdit la vapeur sur les sièges, alors que les guides de vapeur la recommandent sur tissu. On suit le constructeur.
- Vapeur et plafond : la chaleur décolle le tissu, donc taches seulement.
- Pas couvert : les options du catalogue (lavage moteur, siège bébé, désodorisation), qui n'ont pas de fiche de travail.

## Sources des méthodes

Les étapes sont une synthèse à relire avec l'équipe. Couples de serrage, huiles et dosages ne sont pas chiffrés : ils viennent du constructeur ou de la fiche du produit. Les rares repères (carré de 60 × 60 cm, 10 à 30 °C, 24 à 48 h sans eau, grains 800 à 3000) viennent des guides ci-dessous et sont écrits « souvent » ou « environ ».

- Lavage : [Arnold Clark](https://www.arnoldclark.com/blog/maintenance/how-to-valet-your-car-like-a-pro), [Autotrader, 14 étapes](https://www.autotrader.com/car-tips/14-exterior-detailing-steps-pros-use), [Detailed Image](https://www.detailedimage.com/Ask-a-Pro/my-wash-process-for-maintenance-washings/)
- Cire et pneus : [protection](https://www.detailedimage.com/Ask-a-Pro/protection-detailing-guide/), [pneus](https://www.detailedimage.com/Ask-a-Pro/how-to-dress-tires-properly/)
- Intérieur : [The Rag Company](https://the-rag-company.reamaze.com/kb/trcs-standard-operating-procedures-for-detailing/detailing-interior-standard-operating-procedure), [Detail King](https://blog.detailking.com/interior-detailing-guide/), [cuir, Porsche Hendrick](https://hendrick.porsche.com/en/service/service-tips/how-to-clean-leather-car-seats)
- Vapeur : [Detail King](https://blog.detailking.com/how-to-use-vapor-steamer-for-car-detailing/), [YourMechanic](https://www.yourmechanic.com/article/how-to-use-a-steam-cleaner-to-detail-a-car-by-jason-unrau), [Stoner](https://stonercarcare.com/blogs/interior-tips/interior-steam-cleaning-a-practical-step-by-step-guide-for-a-healthier-cabin)
- Décontamination et detailing : [Auto Finesse, 12 étapes](https://www.autofinesse.com/en/blog/guides/12-steps-of-detailing)
- Polissage : [Dr. Beasley's, essai](https://www.drbeasleys.com/wp-content/uploads/2025/11/Polishing-Test-Spot-Checklist.pdf), [Detailed Image](https://www.detailedimage.com/Ask-a-Pro/polishing-detailing-guide/?noamp=mobile), [Jimbo's Detailing](https://jimbosdetailing.com/blogs/car-detailing-tips/how-to-do-paint-correction-step-by-step)
- Céramique : [3M, procédure](https://multimedia.3m.com/mws/media/1993947O/3m-ceramic-coating-application-sop.pdf), [Gyeon](https://gyeonusa.com/blogs/news/how-to-apply-a-ceramic-coating)
- Phares : [Sylvania](https://www.sylvania-automotive.com/on/demandware.static/-/Library-Sites-RefArchSharedLibrary/default/dw52154ccd/images/installation-guide/Headlight%20Restoration%20Essentials%20Kit%20Installation%20Guide.pdf), [Detailed Image](https://detailedimage.com/Ask-a-Pro/restore-your-heavily-oxidized-headlights/amp)
- Diagnostic : [Vehicle Service Pros](https://vehicleservicepros.com/service-repair/diagnostics-and-drivability/article/55286025/finding-your-diagnostic-process)
- Vidange : [FenderBender](https://www.fenderbender.com/running-a-shop/operations/article/33029565/dont-overlook-the-details-of-performing-an-oil-change), [Process Street](https://www.process.st/templates/oil-change-quality-control-checklist/)
- Plaquettes : [Brembo](https://www.bremboparts.com/africa/fr/support/assembly-instructions/CarAM_Pad)
- Atelier qui tourne sans son patron : [BodyShop Business](https://www.bodyshopbusiness.com/sops-the-foundation-of-an-auto-body-shop-that-runs-without-you/)
