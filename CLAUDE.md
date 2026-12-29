# CLAUDE.md — Aoun Auto

Guide pour Claude (et tout développeur) qui travaille sur ce dépôt.

## Le projet

Application de gestion pour un garage en Tunisie : lavage, detailing et mécanique rapide.
Elle s'organise autour de 8 agents IA, chacun installable seul :

1. **Rendez-vous** : répond sur WhatsApp, demande plaque et panne, propose un créneau selon les ponts libres, envoie l'adresse.
2. **Devis** : part du diagnostic, prix des pièces fournisseurs + main d'œuvre, envoi WhatsApp, validation d'un clic.
3. **Suivi** : prévient le client à chaque étape (reçue, sur le pont, pièce attendue, prête, payée), photo, montant, lien de paiement.
4. **Avis** : message le lendemain ; note ≥ 4 → lien Google, note basse → alerte privée au gérant.
5. **Relances** : clients dont la vidange/l'entretien arrive à échéance, proposition de créneau.
6. **Pièces** : pièces sorties par réparation, commande fournisseur préparée puis validée par le gérant.
7. **Planning** : répartit les voitures entre mécaniciens et postes, replace un RDV annulé, réaffecte en cas d'absence.
8. **Page du matin** : voitures du jour, devis en attente, 2 décisions du jour.

En plus : **gestion du stock** et **gestion des employés** (présence, compétences).

Règle métier clé : **l'agent prépare, le gérant valide** tout ce qui engage de l'argent (devis, commandes fournisseur, réponse aux avis négatifs).

## État actuel (v0.1)

- Un seul fichier : `aoun-auto/prototype-v0.1.html` (~600 lignes, HTML + CSS + JavaScript vanilla, aucune dépendance sauf Google Fonts).
- C'est un **prototype de démonstration**, pas l'application réelle :
  - données inventées générées par `seed()`, stockées dans `localStorage` du navigateur ;
  - aucun backend, aucune base de données, aucune authentification ;
  - WhatsApp, Google, paiement et e-mails fournisseurs sont **simulés** (journal « Messages envoyés ») ;
  - l'agent Rendez-vous est un automate à règles (regex dans `detectService()` / `bot()`), pas un LLM.
- Pour le tester : ouvrir le fichier dans un navigateur. Pas de build, pas de tests.

### Organisation du prototype

- Constantes métier en haut du `<script>` : `H0/H1` (8h–18h), `TAUX_MO` (35 DT/h), `TVA` (19 %), `MARGE` (pièces ×1,3), `SERVICES`, `POSTES` (2 ponts, 1 box lavage, 1 box detailing), `ETAPES`.
- État global `S` (clients, rdvs, devis, jobs, stock, commandes, sorties, avis, relances, employes, msgs, chat) + état d'interface `UI`.
- Une fonction de vue par écran (`vMatin`, `vRdv`, `vPlanning`, `vDevis`, `vSuivi`, `vAvis`, `vRelances`, `vStock`, `vEmployes`, `vMessages`, `vPlan`), routage par `location.hash`.
- Actions via attributs `data-a` (objet `A`), formulaires via `data-f` (objet `F`), sélecteurs via `data-ch` (objet `CH`).
- Logique de planning : `freeSlots`, `findPlace`, `busyPoste`, `busyEmp`, `reassign`.

## Hypothèses non confirmées

2 ponts + 1 box lavage + 1 box detailing, ouvert 8h–18h, fermé le dimanche, main d'œuvre 35 DT/h, marge pièces 30 %, TVA 19 %, vidange tous les 6 mois. Clients, employés, fournisseurs et prix sont fictifs. Montants en dinars tunisiens (3 décimales).

## Demandes d'Oussama pour la version réelle (27/11/2026)

- Tarifs : du **lavage simple à 20 DT** jusqu'au **polissage complet à 500 DT**, avec d'autres forfaits et des **options** ; tout le catalogue doit être modifiable par le gérant.
- **Programme de fidélité**.
- **Application Android + iOS** et **site adapté au téléphone** pour communiquer avec le client, donc **gestion des profils** (client, employé, gérant).
- L'application doit pouvoir **gagner de nouvelles fonctionnalités au fil du temps** : modules par fonctionnalité, réglages et catalogue en base, pas de valeurs en dur.
- Oussama est **développeur backend .NET** : la stack est choisie pour qu'il possède tout le code en C#.

Le prompt complet de construction est dans **`docs/PROMPT.md`** (stack, profils, catalogue de départ, fidélité, agents, architecture, ordre de réalisation).

## Décisions du 27/11/2026 (priorité WhatsApp)

Conception et plan : document « Aoun Auto — Conception et plan de l'étape 1 (WhatsApp d'abord) », https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW. Plans détaillés dans `docs/superpowers/plans/`.

- **Priorités** : 1) WhatsApp (notifications « voiture prête », vœux, offres + agent qui répond), 2) caisse journalière, 3) stock, 4) personnel. Le garage n'a pas encore ouvert.
- **Agent WhatsApp** : répond aux prospects (services, prix, adresse, horaires) et aux clients (étape de la voiture, montant) ; prend les demandes de RDV que le gérant valide (boutons Valider/Refuser sur son WhatsApp, relance après 1 h, refus = le gérant rappelle). Il ne répond qu'avec ce qui est en base, sinon il passe la main.
- **WhatsApp** : API Cloud de Meta en direct (pas d'intermédiaire). Hors fenêtre de 24 h, seulement des modèles validés ; offres = marketing, avec consentement du client.
- **IA** : Claude Haiku 5.5 en production, Ollama sur le PC en développement, derrière une interface C#.
- **Hébergement (choix du 02/12/2026, Oracle abandonné)** : **VPS-1 OVHcloud** (2 vCores, 4 Go, 40 Go, x86) à Gravelines, Ubuntu 24.04, **sans engagement** (4,49 € HT/mois lu sur le configurateur OVH le 01/12/2026), payé avec la carte BNP d'Oussama. Docker Compose (API, site client Next.js, PostgreSQL, Caddy ; deux domaines `DOMAINE` pour l'appli du gérant et `DOMAINE_CLIENT` pour le site client, où Caddy envoie `/api/*` à l'API), images construites et déployées par GitHub Actions, sauvegarde chaque nuit sur le serveur et copie sur le PC. Guide : `docs/mise-en-ligne.md`. Le 01/12/2026, OVH ne proposait aucun lieu en Europe pour le VPS-2 ni le VPS-3 : passer à plus grand n'est pas garanti.
- **Développement local** : PostgreSQL via `deploy/docker-compose.dev.yml` sur le port **5440** (5432 et 5433 sont déjà pris sur le PC d'Oussama). SDK .NET 10 ; VS Code + C# Dev Kit.

## Décisions du 09/12/2026 (caisse journalière)

Conception : `docs/superpowers/specs/2026-12-09-caisse-journaliere-design.md` ; plan : `docs/superpowers/plans/2026-12-09-caisse-journaliere.md`.

- **Caisse du jour** : recettes = voitures passées à « payée » ce jour-là (heure de Tunis), le jour où le client paie vraiment ; dépenses notées une par une (TTC) dans une colonne Lavage, Detailing, Mécanique ou **Commun**. Écran en deux services (lavage + detailing / mécanique) + commun, bénéfice par service, liste « à encaisser » (voitures prêtes non payées).
- **Fermeture** : enregistre les totaux du jour. Une voiture payée après la fermeture compte quand même le jour J ; l'écran montre « modifié après fermeture ».
- **Rôles** : le rôle `gerant` est l'**admin** (Oussama) ; le rôle `employe` est le **Comptoir** (comptes créés par l'admin, page Comptes) : atelier + caisse seulement. Politique d'API `Atelier` (gérant ou employé, compte actif).
- **Corrections** : une voiture payée ne change plus, sauf par l'admin. Le comptoir modifie les dépenses du jour tant que la caisse est ouverte ; pour un jour passé ou fermé, il envoie une **demande de correction** que l'admin accepte ou refuse (alerte WhatsApp `demande_correction_caisse`).
- Plus tard : écran de statistiques (les données par poste sont déjà gardées), modes de paiement, comptage du tiroir.

## Décisions du 09/12/2026 (refonte visuelle et tarifs par taille de véhicule)

Conception : `docs/superpowers/specs/2026-12-09-refonte-visuelle-design.md` ; état et suite : `docs/refonte-tarifs-et-reservation.md`.

- **Design** guidé par le skill UI UX Pro Max (2.15.0) : DM Sans (police hébergée dans `wwwroot/fonts`), ardoise nuit `#1E293B` / `#0F172A`, rouge d'action `#DC2626` (un seul appel à l'action par écran), coins 14 px, cibles ≥ 44 px, focus visible, `prefers-reduced-motion`. Jetons CSS `--aa-*` dans `app.css`, mêmes valeurs dans `MiseEnPage/Theme.cs`. Composants partagés dans `AounAuto.UI/Composants` (EnTete, Tuile, PhotoVehicule, Silhouette, Prix).
- **Prix = prestation × catégorie de véhicule**, calculé par le serveur (`GrilleTarifaire`). La grille démarre **vide** : l'appli affiche « Prix à confirmer ». Aucun prix inventé, même en exemple. Les prix uniques du catalogue restent pour l'agent WhatsApp (décision d'Oussama).
- **Catégories configurables** en base (6 au départ), modèles de référence Golf 8 (Compacte), Série 3 et Classe C (Berline).
- **Photos** : Wikimedia Commons (BMW et Mercedes en CC BY-SA 4.0, Golf en CC0), plaques floutées (règle de la marque), marquées « Photo d'illustration », crédits sur `/credits-photos`. Sans photo : silhouette SVG de la catégorie.
- **Photos des prestations** (29/12/2026, site client) : une photo par prestation qui montre le geste (Unsplash, licence gratuite), dans `front-client/public/img/prestations/{cle}-480.webp` et `-960.webp`, format 3:2, sujet lisible au centre même en carré, crédits sur `/credits`.
- **Réservation dans l'appli** (phase 2, après `espace-client`) : crée une demande de rendez-vous que le gérant valide, comme celles de WhatsApp.

## Décisions du 09/12/2026 (espace client et offres)

Conception : `docs/superpowers/specs/2026-12-09-espace-client-offres-design.md` ; plan : `docs/superpowers/plans/2026-12-09-espace-client-offres.md`.

- **Inscription ouverte** : tout numéro tunisien reçoit un code de connexion **par WhatsApp** (pas de SMS) ; le compte client se crée au premier code bon, puis le client donne son prénom (page `/bienvenue`). Les numéros sans compte sont limités par heure (`LimiteCodesNouveauxParHeure`, 30 au départ).
- **Espace client** (mobile d'abord) : voiture en cours (montant visible seulement à « prête »), carte fidélité, avantages, 20 dernières visites ; page `/profil` (date de naissance saisie une seule fois, accord pour les offres WhatsApp).
- **Offres** = déclencheur (carte tous les N passages, premier passage, après un passage, anniversaire, campagne) + cadeau (passage offert ou remise en %) + limites (places, validité, dates, état). Page `/offres` de l'admin.
- Au départ seule la **carte fidélité** est active : 5 lavages payés, le **6e offert**, pour les **50 premiers clients**. En brouillon : −20 % sur le premier detailing, lavage d'anniversaire (bon dans l'appli + message WhatsApp le jour même), 3 lavages offerts après un detailing (valables 90 jours), promo Aïd −15 % (envoyée sur WhatsApp, une fois par client).
- **Cumul** : un passage remisé compte quand même et déclenche les autres offres ; un passage à 0 DT ne compte jamais. **Un seul avantage par passage**, appliqué au comptoir (Atelier → « Avantages (n) ») ; avec un avantage, le comptoir saisit le prix normal et la remise est calculée.
- Annuler un paiement retire les bons nés de ce passage qui ne sont pas encore utilisés ; un bon déjà utilisé reste (l'admin est prévenu).
- Messages marketing : seulement aux clients qui ont accepté les offres ; « STOP » désinscrit. Coût estimé affiché avant l'envoi (`CoutMessageMarketingUsd`, 0,0225 $ par message, estimation non vérifiée sur la grille officielle de Meta).

## Décisions du 10/12/2026 (trois profils de travail)

Maquette : https://claude.ai/artifact/P3rXfXSE6NtWyXrpocQSQw (fonctionnalités par profil, tableau de bord admin, page du matin du gérant, planning).

- **Admin** (rôle `admin`, le propriétaire, numéro `Comptes:TelephoneGerant`) : tarifs, catalogue, offres, comptes, réglages, corrections de caisse, annulation d'un paiement. Voit aussi tout ce que voit le gérant. Au démarrage, ce numéro passe au rôle `admin` s'il avait l'ancien rôle `gerant`.
- **Gérant** (rôle `gerant`, chef d'atelier, compte créé par l'admin) : rendez-vous, messages WhatsApp, atelier, caisse du jour comme le comptoir. Ni prix, ni comptes, ni corrections.
- **Comptoir** (rôle `employe`) : atelier et caisse du jour.
- Politiques d'API : `Admin` (admin), `Gerant` (admin ou gérant), `Atelier` (admin, gérant ou comptoir), toujours avec compte actif sauf `Admin`.

## Décisions du 11/12/2026 (gestion du personnel)

- **Employé ≠ compte** : une fiche (nom, téléphone facultatif, postes lavage / detailing / mécanique, salaire, date d'embauche, note). La plupart des employés n'utilisent pas l'appli. Une personne partie est désactivée, pas supprimée (son historique reste) ; elle est retirée du planning à venir.
- **Planning** : un créneau par employé et par jour (poste + heures), seulement sur un poste de sa fiche ; pas de créneau = repos. « Reprendre la semaine précédente » ne remplace jamais un jour déjà rempli.
- **Présences** : présent, en retard, absent, congé, malade (heures d'arrivée et de départ, note). Congé et maladie peuvent se noter à l'avance.
- **Droits** : admin = fiches, salaires, bilan du mois, aucune limite de date. Gérant = voit l'équipe sans les salaires, fait le planning (aujourd'hui et après) et note les présences (7 derniers jours au plus). Comptoir = pas d'accès. API `/api/personnel`, page `/personnel`.
- `PersonnelEndpoints.LireJourneeAsync` donne qui est prévu / présent par poste pour un jour (utilisable par la page du matin).

## Décisions du 14/12/2026 (achats, stock et accès par profil)

Audit et proposition : document « Achats, stock, factures et remboursements (audit Phase 0) », https://claude.ai/artifact/Gbc4WnLY3W4JwKHxuWj1yj. Lot 1 (ce module) ; lot 2 = remboursements, lot 3 = sorties vers une voiture et consommation par prestation, lot 4 = tableau de bord et exports.

- **Achat** = facture ou ticket fournisseur : lignes (produit en stock ou libellé hors stock), TVA par ligne (0, 7, 13 ou 19 %), timbre à part, total imprimé comparé au calcul, qui a payé (garage, propriétaire, employé), mode (espèces de la caisse, espèces hors caisse, carte, virement, chèque), payé ou à payer. Justificatifs photo ou PDF (10 Mo, 10 par achat) dans `Photos:Dossier/factures`, jamais supprimés.
- **Stock** : la quantité ne change que par un `MouvementStock` (achat, annulation d'achat, correction avec motif). Coût moyen pondéré **TTC** (la société n'existe pas encore, la TVA des achats n'est pas récupérée).
- **Caisse** : seul un achat payé par le garage en espèces de la caisse crée une dépense du jour (`Depenses.AchatId`), non modifiable depuis la caisse. Le comptoir ne le fait que pour aujourd'hui, caisse ouverte.
- **Doublons** : même numéro de facture chez le même fournisseur refusé ; même fichier (SHA-256) refusé ; ticket sans numéro même jour, fournisseur et montant = confirmation. Espèces > 5 000 DT = confirmation.
- **Validation** : un achat saisi par l'équipe est « à valider » (stock déjà à jour) ; l'admin valide ou annule (motif, stock repris, dépense retirée, achat gardé).
- **Accès** : réglés sur la page « Accès des profils » (`/acces-profils`), groupe « Achats et stock » de `Modules.cs` : `stock` (voir le stock), `achats` (saisir, ses achats seulement, sans les coûts), `achats-tous` (tous les achats, coûts, valeur du stock), `produits-fournisseurs`, `achats-valider` et `stock-corriger` (fermés à tous au départ, l'admin a tout). Départ : gérant = stock, achats, achats-tous, produits-fournisseurs ; comptoir = stock et achats. Politiques d'API `AccesModuleHandler.Politique(module)`.
- **Remboursements (lot 2)** : un achat payé de sa poche (propriétaire ou employé) part avec sa demande de remboursement (case cochée par défaut ; sinon bouton sur la fiche de l'achat). États : envoyée (« à décider »), approuvée (tout ou partie), refusée (motif), en partie remboursée, remboursée. Une seule demande en cours par achat ; une refusée peut être refaite. Alerte WhatsApp `demande_remboursement` à l'admin (modèle à faire valider chez Meta), sauf si c'est lui qui l'envoie. L'admin qui approuve son propre achat : noté « auto-approuvé ».
- **Règlements** (`Reglements`) : versements d'un remboursement et paiements des factures « à payer » (plusieurs fois possible, jamais plus que le reste). En espèces de la caisse = dépense du jour (`Depenses.ReglementId`), même règle que les achats pour le comptoir. Une erreur se corrige par une annulation (règlement inverse, motif obligatoire, dépense retirée), jamais par effacement. Un achat avec de l'argent versé ne s'annule pas avant l'annulation des versements ; annuler un achat clôt sa demande ouverte.
- **Journal financier** (`JournalFinancier`) : chaque création, validation, annulation, décision, versement et correction de stock, avec qui, quand et le motif ; affiché dans « Historique » sur la fiche de l'achat.
- Accès : `remboursements-approuver` et `fournisseurs-payer`, fermés à tous au départ. Pages `/remboursements` et `/achats/a-payer` ; le tableau de bord de l'admin compte les achats et remboursements à valider et les factures à payer.
- **Consommation (lot 3)** : une **fiche de consommation** par service (page `/stock/consommation`) donne la quantité de chaque produit par voiture (ex. 0,1 L de shampoing = 10 voitures pour 1 L), pour toutes les catégories ou une seule (la ligne d'une catégorie remplace la ligne générale du même produit). Aucun dosage n'est pré-rempli. Le formulaire « Nouvelle voiture » garde le service choisi (`Passages.ServiceId`). Quand la voiture passe à « prête », les produits de la fiche sortent du stock (réglage `ConsommationAutomatique`, actif au départ, l'admin le coupe), une seule fois par voiture, jamais sous zéro (le manque est noté dans le motif) ; une erreur ne bloque jamais « prête ». Page `/stock/voitures/{id}` (bouton « Produits » de l'atelier) : sorties à la main, fiche appliquée à la main, annulation d'une sortie (mouvement inverse au même coût, motif obligatoire), coût des produits et marge sans main-d'œuvre (visibles avec `achats-tous`). Module `stock-sortir` ouvert au gérant et au comptoir au départ ; les fiches se modifient avec `produits-fournisseurs`.
- **Achats en chiffres (lot 4)** : page `/achats/tableau-de-bord` (accès `achats-tous`, pas de nouveau module) : période ce mois, mois dernier, cette année ou dates au choix (400 jours au plus) ; achats TTC hors annulés, factures à payer et reste à rembourser (dus aujourd'hui), valeur du stock ; répartition par payeur, catégorie, fournisseur (7 + « autres »), mois et mode de paiement ; remboursements et mouvements de stock de la période ; produits passés sur les voitures par service et par produit. Exports pour le comptable : **Excel** (ClosedXML, MIT : résumé, achats, lignes, règlements, remboursements, stock du jour, mouvements, journal ; les annulés restent listés) et **résumé PDF** (QuestPDF, licence Community gratuite sous 1 M$ de chiffre d'affaires annuel). Lecture seule, montants TTC, aucun classement comptable (avertissements écrits dans les fichiers). API `/api/achats/tableau-de-bord`, `/api/achats/export/excel`, `/api/achats/export/pdf`.
- Pas encore de société ni de compte bancaire (14/12/2026) : rien n'est classé comptablement ; points à valider par un comptable dans le document.
## Décisions du 14/12/2026 (profils d'atelier et contrôle qualité)

- **Nouveaux profils** créés par l'admin (page Comptes) : `lavagiste` (lavage + detailing), `mecanicien` (mécanique), `apprenti` (voit tous les postes, ne change rien), `qualite` (contrôle qualité). Page `/poste` : voitures du poste, sans nom, téléphone ni montant du client.
- **Accès mécanique** : un lavagiste demande au gérant l'accès à la mécanique pour la journée (mécanicien absent) ; le gérant accepte, refuse ou reprend l'accès (page `/acces-mecanique`, alerte WhatsApp `demande_acces_mecanique` à faire valider chez Meta). L'accès s'arrête seul à minuit (heure de Tunis).
- **Contrôle qualité** : le poste envoie la voiture « au contrôle » ; le contrôleur suit la liste sur tablette ou téléphone (OK / Défaut / N/A, note sur chaque défaut, rappel de l'état des lieux), valide ou renvoie en retouche. Liste en base (34 points de départ : remise au client, extérieur, intérieur, detailing, mécanique), modifiable par l'admin (`/qualite/points`). Réglage `ControleQualiteObligatoire` (actif au départ depuis le 23/12/2026) : s'il est actif, « prête » est refusé sans contrôle réussi.

- **Accès des profils** (demande d'Oussama : « gérer les accès pour chaque profil ») : l'admin ouvre ou ferme chaque module à chaque profil (page `/acces-profils`, table `DroitsProfils`). Modules : matin (page du matin), rendez-vous, messages, atelier, caisse, personnel, postes (mon poste), qualite, acces-mecanique (`Domain/Comptes/Modules.cs`). Accès de départ = ce que faisait l'appli avant. Une politique d'API par module (`AccesModuleHandler.Politique(module)`, compte actif exigé) remplace les anciennes `Gerant`, `Atelier`, `Poste`, `Qualite`. Le gérant arrive sur sa page du matin si le module « matin » lui est ouvert, avec dessous ses autres modules. Restent à l'admin seul : tarifs, catalogue, offres, comptes, réglages, corrections de caisse, salaires et bilan du mois, annulation d'un paiement. Côté appli, `MiseEnPage` bloque la page d'un module fermé et l'accueil de l'équipe montre une tuile par module ouvert (`/api/moi/modules`).

## Décisions du 16/12/2026 (accueil par QR code, notifications, carte Wallet)

- **QR code du comptoir** : il ouvre `/arrivee` de l'appli client (Next.js). Client déjà connecté sur ce téléphone → sa carte fidélité ; sinon numéro (prérempli s'il a déjà été saisi sur ce téléphone), code WhatsApp, puis prénom, **date de naissance** et accord pour les promos, puis proposition des notifications. Affiche à imprimer : `/affiche` (depuis l'adresse publique, pas localhost).
- **Appareils** (`AppareilsClients`) : identifiant tiré au hasard et gardé par le navigateur, plateforme et navigateur lus dans le User-Agent, modèle si Chrome le donne, appli installée ou non, nombre de visites. Sert à reconnaître un client qui revient ; rien d'autre n'est suivi.
- **Notifications du navigateur (Web Push)** : gratuites, codées sans bibliothèque (`ChiffrementWebPush`, RFC 8291 + VAPID). Clés VAPID dans la configuration (`WebPush:ClePublique/ClePrivee`) ou créées une fois en base (`ClesServeur`). Seuls les services de notifications connus (Google, Mozilla, Apple, Microsoft) sont acceptés. Sur iPhone, seulement une fois l'appli ajoutée à l'écran d'accueil (iOS 16.4+).
- **Promos** : un client qui a accepté les offres et activé les notifications reçoit la promo **par notification** (gratuit) ; les autres sur WhatsApp. L'aperçu de l'admin montre les deux nombres ; le coût n'est compté que pour WhatsApp.
- **Carte fidélité** au format carte bancaire avec un **numéro de membre** (`Clients.NumeroMembre`, séquence PostgreSQL, affiché « AA 000 042 »).
- **Google Wallet** (gratuit) : lien « Ajouter à Google Wallet » signé par le serveur (compte de service), carte mise à jour après chaque paiement, annulation ou correction (`MiseAJourWallet`). Bouton masqué tant que `GoogleWallet:IdEmetteur`, la clé et `GoogleWallet:Origine` (https) ne sont pas renseignés ; mode démo chez Google jusqu'à l'accès de publication. Guide : `docs/mise-en-ligne.md` section 11.
- **Apple Wallet** : demande un compte Apple Developer payant (99 $/an) ; pas fait, en attente de la décision d'Oussama.

## Décisions du 19/12/2026 (écran de réservation premium)

Détails : `docs/reservation-premium.md`.

- Page `/reserver` du front client refaite en 5 étapes (prestation, véhicule, date et heure, coordonnées, confirmation), fond photo plein écran sous dégradé noir, cartes en verre dépoli, couleurs `#080808` / `#E50914` / `#A5A5A5` (jetons `noir`, `rouge-vif`, `metal`, propres à cet écran).
- La demande garde en plus l'année du véhicule, l'immatriculation, un numéro à appeler (si différent du WhatsApp du compte) et un commentaire ; visibles sur la page Rendez-vous du gérant.
- La catégorie reste déduite du modèle (pas choisie par le client). Rien n'est affiché comme confirmé avant la validation du gérant.
- Prestations renommées (Lavage Premium, Nettoyage intérieur, Protection céramique) et Rénovation des phares ajoutée, masquée jusqu'à ce que l'admin l'active. Sur téléphone : en-tête avec la photo du studio d'Oussama, cartes au style de ses visuels, vitrine Mercedes Classe C / BMW Série 3.

## Décisions du 23/12/2026 (le garage sans le gérant)

Détails et sources : `docs/autonomie-atelier.md`.

- **Étapes par prestation** (`EtapesTravail`, page `/etapes` de l'admin), recopiées sur la voiture au départ (`LignesTravail`) et cochées sur `/poste/{id}`, avec nom et heure. Exception, après le retour d'Oussama (« pas pratique pour le lavagiste ») : au lavage et au detailing, un moment entier (avant, extérieur, intérieur) se confirme d'un bouton à la pause, sauf les étapes de sécurité (réglage `ValiderParBloc`). L'appli aide l'employé, elle ne le ralentit pas : ni chronomètre ni classement. N/A avec raison, jamais pour une étape de sécurité.
- **Listes de niveau pro** pour chaque prestation (demande d'Oussama) : `DonneesTravail.cs`, insérées une fois par migration, pas par `HasData` ; sources et choix dans `docs/autonomie-atelier.md`. Sièges chauffants ou à airbag : jamais trempés ni passés à la vapeur.
- **Contrôle qualité point par point** : bouton « Tout conforme » retiré ; un point peut être exclu de certaines prestations (`SaufServices`).
- Réglages `EtapesObligatoires` et `ControleQualiteObligatoire` **actifs au départ**. « Prête » sans contrôle : seulement un responsable, avec un motif (`ExceptionsAtelier`).
- **Mécanique** : compte rendu obligatoire (kilométrage, travaux faits), gardé dans l'historique de la **plaque**, même après un changement de propriétaire. Recherche `/vehicules`.
- **« Je suis bloqué »** (`Signalements`, modèle WhatsApp `blocage_atelier` à faire valider chez Meta), **ouverture et fermeture** (`/routines`, module `routines`), **remplaçant pendant une absence** (`AbsencesAdmin`, 60 jours au plus ; accès du gérant, jamais l'argent ni les règles) et suivi à distance (`/autonomie`).
- Une prestation se retrouve par sa `PrestationCle`, pas par son numéro : les prestations ajoutées par migration n'ont pas d'`Id` fixe.

## Décisions du 26/12/2026 (vitres teintées, étapes montrées au client)

Détails : `docs/vitres-teintees-et-etapes-client.md`.

- **Étapes montrées au client** : 5 à 7 par prestation (`Domain/Catalogue/EtapesClient.cs`), résumé de la fiche d'atelier `EtapesTravail`, à relire quand une fiche change. Visibles sans connexion sur `/prestations/{cle}` et dans `/reserver`.
- **Vitres teintées** (`vitres-teintees`, arrière seulement) : masquées jusqu'à ce que l'admin confirme la règle tunisienne, saisisse durée et prix, puis les active. Aucun pourcentage légal ni prix affiché.

## Décisions du 26/12/2026 (page d'accueil publique)

- `/` du site client est visible **sans connexion** : Réserver et Services en haut, offres juste dessous, prestations, déroulement, questions, contact. Inspiration demandée par Oussama : customdetailing.pl et pure-detail.com (mise en page seulement, aucun texte ni photo repris). Un client connecté garde son espace client sur la même adresse.
- Une offre y paraît seulement si l'admin l'a activée, qu'elle est en cours et qu'il reste des places (`/api/offres`, public). Une prestation y paraît si elle est réservable. Aucun prix, avis ou chiffre inventé.
- Bandeau **Porsche 911 rouge** (demande d'Oussama du 27/12/2026) au-dessus du déroulement : photo Unsplash libre de droits, créditée sur `/credits`, pas celle de Pitstop.
- La connexion ramène à la page demandée (`/connexion?retour=…`), avec la prestation déjà cochée.

## Décisions du 26/12/2026 (chat du site client)

- **Fenêtre de chat** en bas à droite du site (demande d'Oussama, modèle : pitstop-tunisie.com) : accueil en derja, boutons RDV et Devis, photo, image, message. Nom de l'assistante : « Aya » (à confirmer), logo du garage, toujours présentée comme automatique.
- Même agent que WhatsApp (`BoucleAgent`, outils, filtre du texte libre). Les boutons répondent depuis la base **sans IA** ; seules les questions écrites appellent l'IA, avec un plafond par jour.
- **Prix du chat = grille par taille de véhicule**, comme le reste du site (« prix à confirmer » tant qu'elle est vide), pas les prix uniques de l'agent WhatsApp.
- **Rendez-vous** : le chat renvoie vers `/reserver`. **Devis** : besoin, voiture, prénom, téléphone, photos (6 au plus) ; le garage répond dans le chat, par téléphone ou WhatsApp. L'IA ne regarde pas les photos et ne donne jamais de prix de devis.
- Visiteur anonyme reconnu par un jeton du navigateur ; un client connecté peut aussi demander l'état de sa voiture et de ses rendez-vous.
- Côté garage : page Messages → « Chat du site » (module `messages`), alerte WhatsApp `message_site` (à faire valider chez Meta) seulement si le visiteur est joignable.

## Décisions du 29/12/2026 (version téléphone du site client)

Demande d'Oussama : le téléphone est l'usage principal des clients, le site doit s'y comporter comme une application. Détails : `docs/version-telephone.md`.

- **Barre du bas** pour tous, visiteurs compris : Réserver au milieu, le chat dans « Aide ». Sur téléphone, le bouton rond du chat ne flotte plus au-dessus des pages (il cachait des boutons) ; une page sans barre du bas porte `BoutonAide` dans son en-tête et s'ajoute à `AIDE_INTEGREE` (`fenetre-chat.tsx`).
- **Choix dans une feuille** qui monte du bas (`components/feuille.tsx`) : fiche d'une prestation, marque, modèle, compte. Pas de `datalist` sur téléphone.
- **Présentation de l'ordinateur inchangée** pour l'accueil public et la réservation (demande du 19/12).
- Tout élément collé en haut ou en bas tient compte de `env(safe-area-inset-*)` : l'appli installée sur iPhone passe sous l'heure et la barre d'accueil.

## Cible technique (proposée le 27/11/2026, à confirmer)

- **ASP.NET Core (.NET 10 LTS) Web API**, monolithe modulaire, **EF Core + PostgreSQL**, ASP.NET Core Identity + JWT (connexion par téléphone), **SignalR** (messagerie, suivi), **Hangfire** (tâches programmées).
- Agents : services C# qui appellent l'**API Claude** avec des outils (tool use).
- Clients : **Blazor Web App installable (PWA)** d'abord, pour le client et l'atelier, interface dans une Razor Class Library, MudBlazor, Web Push (marche sur iPhone depuis iOS 16.4). Applis des stores plus tard en **.NET MAUI Blazor Hybrid** en réutilisant la même interface.
- WhatsApp Cloud API (Meta), push Web Push (puis FCM/APNs), paiement Konnect ou Flouci ou sur place, lien fiche Google Business Profile ; chaque intégration derrière une interface C#.
- Poste de travail d'Oussama : **PC Windows, pas de Mac, un iPhone** pour tester. Tout doit se développer depuis Windows ; un build iOS passera par un runner macOS GitHub Actions (ou Codemagic) et TestFlight, avec un compte Apple Developer.
- Hébergement : VPS-1 OVH (voir Décisions), Docker Compose (API + Blazor, PostgreSQL, Caddy pour le HTTPS), sauvegarde quotidienne, déploiement par GitHub Actions.
- Ordre des agents conseillé : Rendez-vous → Suivi + paiement → Devis → Page du matin → les 4 autres.

## Ce qui manque

- Vrais paramètres du garage (postes, horaires, services, tarifs).
- Backend, base de données, comptes utilisateurs et rôles (gérant / employé).
- Intégrations réelles : WhatsApp Business, paiement, Google.
- Agents réels (LLM) à la place des règles et des messages simulés.
- Abonnements, messagerie client dans l'appli, applis mobiles.
- Tests, README, structure de projet (package.json, etc.).

## Conventions de travail

- Langue : **français** pour l'interface, les messages clients et les échanges avec Oussama.
- Interface pensée d'abord pour le téléphone.
- Branches : `main` = état stable ; travail sur `ameliorations` (ou une branche dédiée), jamais directement sur `main`.
- Ne jamais envoyer de vrais messages (WhatsApp, e-mail) ni engager de paiement sans validation explicite.
