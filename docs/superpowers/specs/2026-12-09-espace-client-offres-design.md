# Espace client et système d'offres — conception

Date : 09/12/2026. Branche : `espace-client` (partie de `caisse-journaliere`, PR 2 non fusionnée).

## Intention

Aujourd'hui un client qui se connecte voit « Bientôt disponible », et il ne peut même pas se connecter : il n'existe que comme fiche WhatsApp (`Client` : numéro, nom), sans compte. Oussama veut que **chaque client soit enregistré avec la fidélité** : c'est ce que le client vient chercher dans l'appli en plus de WhatsApp (l'agent WhatsApp donne déjà l'étape de la voiture, le montant et prend les rendez-vous).

Il a choisi un **système d'offres complet dès maintenant** (approche B), parce qu'après la carte de lancement il veut lancer d'autres offres pour attirer de nouveaux clients ou pour les envoyer à ses clients.

## Les offres à savoir gérer (demandées par Oussama)

1. **Carte fidélité** : 5 lavages payés, le **6e offert**, réservée aux **50 premiers clients**.
2. **Premier detailing** : −20 % pour un client qui n'a jamais fait de detailing.
3. **Anniversaire** : 1 lavage offert le mois de l'anniversaire.
4. **Après un detailing payé** : 3 lavages offerts.
5. **Promo de l'Aïd** : une remise entre deux dates, annoncée sur WhatsApp aux clients qui ont accepté.

## Objectifs

- **Tout le monde peut s'inscrire** avec son numéro tunisien et un code reçu sur WhatsApp, puis et voir **ses avantages** : sa carte (tampons), ses bons, les promos en cours.
- L'admin crée, modifie, met en pause et arrête des offres **sans toucher au code**, à partir de quelques types de déclencheurs et de cadeaux.
- Le comptoir voit les avantages d'un client sur sa voiture à l'atelier et en utilise un d'un geste ; le montant et la caisse suivent.
- L'admin envoie une promo sur WhatsApp aux clients qui ont accepté, en voyant avant l'envoi combien de messages partiront et le coût estimé.

## Non-objectifs (cette fois)

- Points en dinars, paliers Bronze/Argent/Or, parrainage, abonnements (dans `docs/PROMPT.md`, pas demandés).
- Prise de rendez-vous depuis l'appli (l'agent WhatsApp le fait), devis, paiement en ligne, messagerie dans l'appli, notifications push.
- Code de connexion par vrai SMS (plus tard, en secours, pour les clients sans WhatsApp).
- Écran de statistiques des offres.

## Anti-objectifs (échec même si « ça marche »)

- Un client voit les données d'un autre client (voitures, bons, numéro).
- Les inscriptions ouvertes servent à envoyer des codes en masse (coût Meta, abus).
- Un avantage est utilisé deux fois, ou un bon change un montant déjà annoncé au client sans trace.
- La caisse ne correspond plus à l'argent réellement encaissé.
- Un message promo part à un client qui n'a pas accepté, ou part sans que l'admin l'ait lancé lui-même.

## Contraintes

- Règles de la caisse (`2026-12-09-caisse-journaliere-design.md`) : recettes = `Passage.MontantTtc` des voitures payées ce jour-là ; une voiture payée ne change plus sauf par l'admin ; le montant annoncé à « prête » ne change plus.
- Règles d'accès appliquées **dans l'API** (politiques + filtre par client), jamais seulement dans l'interface.
- Une voiture n'est pas liée à un service du catalogue : un passage a un `Poste` (Lavage, Detailing, Mécanique) et un texte `Travaux`. **Un lavage = un passage au poste Lavage ; un detailing = un passage au poste Detailing.**
- WhatsApp hors fenêtre de 24 h : modèles validés par Meta seulement ; une promo est un modèle **marketing**, payant au message, avec consentement du client. Estimation non vérifiée sur la grille officielle : ~0,0225 $ par message si la Tunisie est dans « Rest of Africa » (tableau SleekFlow, octobre 2026). Le coût affiché par l'appli vient d'un réglage modifiable, pas d'une valeur en dur.
- Montants en DT, 3 décimales, arrondi `AwayFromZero` comme le reste du code.

## Approches envisagées

- **A. Carte tampons réglable seulement** : rapide, mais chaque nouvelle offre demande du code.
- **B. Système d'offres complet (choisi par Oussama)** : déclencheur + cadeau + limites, couvre les 5 offres et les suivantes du même genre. Plus long.
- **C. Points en dinars** échangés contre un lavage : plus souple, plus dur à expliquer qu'un « 6e lavage offert ».

## Conception

### 1. Comptes clients (inscription ouverte, décision d'Oussama du 09/12/2026)

- **Inscription ouverte** : tout numéro tunisien valide peut demander un code. Le code part **par WhatsApp** (modèle d'authentification `code_connexion`, déjà en place ; choix d'Oussama, pas de SMS).
- Protection contre les abus : la limite actuelle (3 codes par numéro et par 10 minutes) reste ; *choix de Claude :* une limite globale de codes vers des numéros **sans compte** (réglage, par défaut 30 par heure), au-delà de laquelle la demande répond « réessayez plus tard ».
- À la première bonne vérification du code pour un numéro sans compte, l'API crée un `Utilisateur` avec le rôle `client` et, si besoin, la fiche `Client` (même numéro). L'écran demande ensuite le prénom (obligatoire) avant d'ouvrir l'espace client. Un client déjà connu (WhatsApp, atelier) retrouve directement ses voitures et ses tampons.
- Les comptes existants (admin, comptoir) gardent leur rôle. Lien `Client` ↔ `Utilisateur` par le numéro E.164 ; l'API retrouve le `Client` par le `phone_number` du jeton.
- Politique d'API `Client` (rôle `client`, compte actif). Toutes les routes `/api/client/...` filtrent par ce client.
- *Choix de Claude :* un numéro d'admin ou de comptoir qui est aussi client ne voit pas l'espace client dans cette version (un seul rôle par numéro).

### 2. Profil client

Nouveaux champs sur `Client` : `DateNaissance` (DateOnly?, saisie une seule fois par le client, modifiable ensuite par l'admin seulement), `AccepteOffres` (bool, défaut faux) et `AccepteOffresLe`. Le client change son consentement dans l'appli ; *choix de Claude :* le comptoir peut aussi le cocher à l'atelier quand le client l'accepte de vive voix.

### 3. Modèle des offres

`Offre` :
- `Nom` (affiché au client), `Description` courte, `Active`, `DebutLe` / `FinLe` (optionnelles, heure de Tunis).
- **Déclencheur** (`TypeDeclencheur`) :
  - `CumulPassages(poste, nombre)` : tous les *nombre* passages payés au poste, un bon. (Carte : Lavage, 5.)
  - `PremierPassage(poste)` : le client n'a encore aucun passage payé à ce poste. (Premier detailing.)
  - `ApresPassage(poste)` : un passage payé à ce poste donne le bon. (Après detailing.)
  - `Anniversaire` : le mois de naissance du client.
  - `Campagne` : tous les clients, entre `DebutLe` et `FinLe`. (Aïd.)
- **Cadeau** : `PassageOffert(poste, quantite)` ou `Remise(pourcentage, poste ou tous)`.
- **Limites** : `MaxClients` (participants ; null = illimité), `ValiditeJours` du bon (null = sans fin), `Active`.
- *Choix de Claude :* un avantage `Campagne` ou `PremierPassage` s'utilise **une fois par client** et par offre (on cherche un `Bon` utilisé de cette offre avant de l'afficher).

`Participation(OffreId, ClientId, InscritLe)` : un client entre dans une offre limitée la première fois qu'il en profite (premier tampon de la carte, premier bon). Quand `MaxClients` est atteint, plus personne n'entre ; ceux qui sont dedans continuent.

`Bon(OffreId, ClientId, Cadeau, CreeLe, ExpireLe, UtiliseLe, PassageId)` : un avantage individuel. `PassageOffert` de quantité 3 = 3 bons.

### 4. Quand les bons naissent

- Au passage à **« payée »** (dans la même transaction que le changement d'étape) : on évalue les offres `CumulPassages`, `ApresPassage` pour ce client et ce poste. **Les offres se cumulent (décision d'Oussama, 09/12/2026)** : un passage payé avec une remise compte comme les autres (un premier detailing à −20 % donne aussi les 3 lavages offerts ; un lavage remisé pendant l'Aïd compte comme tampon). Seul un passage payé **0 DT** (passage offert) ne compte pas comme tampon et ne déclenche rien (sinon un lavage offert en rapporte un autre).
- Tampons = nombre de passages payés au poste (montant > 0), depuis l'inscription à l'offre, moins ceux déjà convertis en bons. Ils ne sont pas stockés à part : ils se recalculent.
- `PremierPassage` et `Campagne` ne créent pas de bon à l'avance : ce sont des **avantages disponibles** calculés à la lecture (le client y a droit tant que la condition tient). Utilisés, ils laissent une trace `Bon` utilisé.
- `Anniversaire` : un travail Hangfire quotidien crée le bon le 1er jour du mois de naissance, valable jusqu'à la fin du mois ; si la date est saisie pendant ce mois, le bon est créé tout de suite. Un seul par an. **Le jour de l'anniversaire, un message WhatsApp automatique** (décision d'Oussama) part aux clients qui ont accepté les offres : modèle marketing `anniversaire` à faire valider par Meta (« Joyeux anniversaire {{1}} ! {{2}} vous offre {{3}} jusqu'au {{4}}. »), environ 0,02 $ par message (estimation non vérifiée). Construit et testé avec l'envoi simulé tant que Meta n'a pas validé le modèle.
- Si l'admin annule un paiement (payée → prête), les bons nés de ce passage et non utilisés sont supprimés ; s'ils sont déjà utilisés, ils restent (l'admin voit l'avertissement).
- *Choix de Claude :* une correction d'une voiture payée (route `/correction` ou demande de correction acceptée) qui change le poste ou le montant est traitée comme « annuler puis payer de nouveau » : les bons non utilisés nés du passage sont retirés, puis les offres sont réévaluées. Chaque bon garde `PassageOrigineId` pour ça.

### 5. Utilisation au comptoir

- Sur la carte d'une voiture à l'atelier (étape reçue ou en cours, montant saisi), un bouton « Avantages (n) » liste les bons et avantages du client **qui s'appliquent à ce poste**.
- « Utiliser » : `PassageOffert` → montant 0 ; `Remise` → montant × (1 − %), arrondi au millime. Le montant d'origine et l'avantage utilisé sont gardés sur le passage (`MontantAvantRemise`, `BonId`). **Un seul avantage par passage.**
- *Choix de Claude :* si le montant change après l'utilisation d'une remise, la remise est recalculée sur le nouveau montant (le pourcentage est gardé) ; un passage offert reste à 0. La route `/etape` accepte un montant 0 seulement si le passage porte un avantage `PassageOffert`.
- Retirer l'avantage est possible tant que la voiture n'est pas « prête ». À « prête », le montant annoncé au client est le montant après remise. *Choix de Claude :* le modèle Meta `voiture_prete` ne change pas (pas de nouvelle validation à attendre) ; le nom de l'avantage n'est ajouté que dans le texte libre, quand la fenêtre de 24 h est ouverte.
- La caisse ne change pas de règle : elle compte `MontantTtc`. *Choix de Claude :* la ligne de recette affiche le nom de l'avantage, et le résumé du jour montre le total des remises (pour suivre ce que coûtent les offres).
- `CorrectionPassage` (admin) accepte un montant 0 si le passage porte un avantage `PassageOffert`.

### 6. Espace client (téléphone d'abord)

Page d'accueil client, à la place de « Bientôt disponible » :

```
Bonjour Sami
Mes avantages
●●●○○  Carte lavage : 3 / 5 — encore 2 et le prochain est offert
🎁 2 lavages offerts (après detailing) — jusqu'au 10/01
🏷️ −20 % sur ton premier detailing
🌙 Promo Aïd : −15 % jusqu'au 20/03

Ma voiture au garage
TU 123 456 — en cours — prête vers 16 h 30

Mes visites
05/12 Lavage 20,000 DT · 28/11 Detailing 180,000 DT
```

Écran « Mon profil » : nom, date de naissance (une fois), case « Je veux recevoir les offres sur WhatsApp ». *Choix de Claude :* la voiture en cours et l'historique sont inclus parce qu'ils viennent sans effort des passages et rendent la page utile dès la première visite.

### 7. Administration des offres

Page **Offres** (admin seulement) : liste avec état (active, en pause, terminée, complète 50/50), nombre de participants et de bons utilisés ; formulaire de création/modification par type de déclencheur. Les 5 offres d'Oussama sont proposées comme **modèles pré-remplis** ; *choix de Claude :* seule la carte fidélité (5 lavages, 6e offert, 50 clients) est créée active au départ, les autres en brouillon.

Une offre déjà utilisée ne change plus de type ni de cadeau (on la termine et on en crée une autre) ; nom, dates, limite et état restent modifiables.

### 8. Envoi d'une promo sur WhatsApp

- Depuis une offre `Campagne`, bouton « Envoyer sur WhatsApp » : l'écran affiche le nombre de clients qui ont accepté et le coût estimé (nombre × `CoutMessageMarketing` des réglages), puis l'admin confirme.
- Aucun modèle marketing n'est encore validé chez Meta : le code est construit et testé avec l'envoi simulé ; le vrai envoi attend la validation du modèle par Meta (texte proposé dans `docs/developpement.md`).
- Envoi par Hangfire, un message à la fois, modèle Meta marketing `offre_promo` (« Bonjour {{1}}, {{2}} chez {{3}} jusqu'au {{4}}. »). Chaque envoi est enregistré dans la conversation du client (comme `MessagesClient`) ; un client ne reçoit qu'une fois la même campagne.
- Réponse « STOP » ou désinscription dans l'appli → `AccepteOffres = false`. *Choix de Claude :* l'agent WhatsApp reconnaît « stop » et désinscrit.

## Ce qui est laissé au constructeur

- Noms exacts des tables, routes et DTO, découpage des migrations, mise en page MudBlazor dans le style des pages existantes.
- Ordre de livraison conseillé : comptes clients → offres et bons (domaine + tests) → utilisation à l'atelier et caisse → espace client → page Offres → envoi WhatsApp.
- Tests : règles des offres dans le domaine (xUnit, sans base), API avec la base de test Docker comme les tests existants, dont l'isolation entre clients.
