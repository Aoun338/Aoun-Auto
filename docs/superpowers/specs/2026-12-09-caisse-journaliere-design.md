# Caisse journalière — conception

Date : 09/12/2026. Demandée par Oussama (priorité 2 après WhatsApp).

## Pourquoi

Le soir, à la fermeture, on veut **fermer la caisse** : voir le total encaissé du jour, **noter toutes les dépenses**, et
**séparer les services** pour connaître le **bénéfice de chacun**. Le but à long terme : des **statistiques pour prendre des
décisions** (quel service rapporte vraiment).

La caisse sera tenue au quotidien par **une personne au comptoir**. Oussama, en **admin**, garde la main : lui seul modifie ce qui
est déjà payé ou passé, et il valide les corrections demandées par le comptoir.

Le garage n'a pas encore ouvert ; il n'y a pas d'historique à reprendre.

## Ce qui existe

- `Passage` (atelier) : `MontantTtc`, `Poste` (`Lavage`, `Detailing`, `Mecanique`), `Etape` (Reçue → En cours → Prête → Payée),
  `PayeeLe`. Le paiement d'une voiture = passage à « payée ». « Prête » exige déjà un montant, et le montant ne change plus
  après « prête ».
- Aujourd'hui `PUT /api/gerant/passages/{id}/etape` accepte « payée » depuis n'importe quelle étape, permet de revenir en arrière
  depuis « payée », et réécrit `PayeeLe` à chaque appel.
- Comptes : connexion par numéro + code (WhatsApp). Rôles `gerant`, `employe`, `client` déjà déclarés ; un seul compte existe,
  celui du gérant (`Comptes:TelephoneGerant`). Aucun écran pour créer un compte. Seule la politique `Gerant` existe.
- Alerte WhatsApp au gérant : modèle avec boutons, comme pour les rendez-vous (`ServiceRendezVous.AlerterGerantAsync`).
- Fuseau : `HeureTunisie` (UTC+1 fixe). Montants `decimal(10,3)` TTC. TVA : `ReglagesGarage.TauxTva`.

## Objectifs

1. **Recettes du jour** = voitures payées ce jour-là (jour de `PayeeLe`, heure de Tunis), montant `MontantTtc`, par poste.
   Le client qui revient payer plus tard compte le jour où il paie.
2. **Dépenses du jour** : montant TTC, libellé, et une **colonne** : Lavage, Detailing, Mécanique ou **Commun** (loyer, électricité…).
3. **Résumé** en trois colonnes affichées : « Lavage + detailing », « Mécanique », « Commun » (dépenses seulement). Pour chacune :
   recettes, dépenses, bénéfice. Puis **bénéfice du jour** = recettes − dépenses (commun compris). TVA incluse à titre indicatif :
   `recettes × taux / (1 + taux)`.
4. **À encaisser** : voitures « prêtes » pas encore payées (client, immatriculation, montant, prête depuis).
5. **Fermer la caisse** du jour : enregistre les totaux à cet instant (instantané). Le comptoir ne peut plus toucher aux dépenses
   de ce jour.
6. **Payée après fermeture** : compte quand même le **jour J**. Le résumé d'un jour fermé affiche toujours les chiffres réels du jour,
   plus « total à la fermeture » et une ligne **« modifié après fermeture : +X DT »** quand les deux diffèrent (paiement tardif ou
   correction). Rien ne change sans que ce soit visible.
7. **Admin** (Oussama) : peut tout modifier directement — dépenses de n'importe quel jour (fermé ou non), montant et poste d'une
   voiture payée, et annuler un paiement (retour à « prête »).
8. **Comptoir** : atelier + caisse. Il ajoute, modifie et supprime les dépenses **du jour tant que la caisse n'est pas fermée**, et il
   ferme la caisse. Pour un **jour passé** ou un **jour fermé**, ou pour une **voiture déjà payée**, il envoie une **demande de
   correction** (avec un motif) ; l'admin l'accepte (elle s'applique) ou la refuse. L'admin est prévenu sur WhatsApp.
9. **Comptes** : l'admin crée un compte comptoir (numéro + nom) depuis l'appli, voit la liste, et peut désactiver un compte.
10. Données gardées **par poste exact** pour les statistiques futures.

## Non-objectifs (pour plus tard)

- Mode de paiement, comptage du tiroir, fond de caisse, écart de caisse.
- Écran de statistiques (les données sont prêtes).
- Ventes sans voiture, acomptes, remboursements, paiement partiel.
- Gestion complète du personnel (présence, compétences, planning) : seulement la création de comptes comptoir ici.
- Accès du comptoir aux messages WhatsApp, rendez-vous, catalogue, réglages.

## Anti-objectifs

- Un chiffre fermé qui change sans que l'admin le voie.
- Le comptoir qui modifie le passé sans validation de l'admin.
- Un encaissement compté deux fois ou sans montant.

## Approches étudiées

- **A. Journal des encaissements** (ligne écrite au paiement, jour fermé figé). Plus de code, extensible.
- **B. Calcul direct depuis l'atelier** (**choisie par Oussama**) : recettes recalculées depuis les passages payés, dépenses dans
  leur table, instantané à la fermeture. Oussama l'a choisie parce qu'un client peut payer plus tard : la recette doit venir de l'atelier,
  le jour où il paie. Le jour fermé qui bouge est rendu visible (point 6) au lieu d'être interdit.

## Décisions d'Oussama

- Deux services : lavage (avec detailing) / mécanique ; dépenses rattachées à un service + colonne « Commun ».
- B ; payée après fermeture = jour J.
- Une voiture payée ne change plus, sauf par l'admin.
- Correction d'un jour passé par le comptoir = demande validée par l'admin.
- Compte admin pour lui, compte comptoir créé depuis l'appli, accès atelier + caisse seulement, demandes dans l'appli + WhatsApp.
- Statistiques plus tard.

## Choix de Claude (non contredits ou à vérifier)

- Stockage par poste exact, affichage en deux colonnes.
- Pas de mode de paiement ni de comptage du tiroir pour l'instant ; heure de Tunis ; montants TTC.
- Le rôle `gerant` existant **est** l'admin (affiché « Admin ») ; le comptoir utilise le rôle `employe` existant (affiché « Comptoir »).
- Le comptoir comme l'admin peuvent fermer la caisse ; la fermeture n'est pas annulable (pas de réouverture).
- Une demande refusée ne change rien ; le comptoir voit son statut (en attente, acceptée, refusée).
- Si l'objet d'une demande a changé entre-temps (dépense supprimée, voiture déjà corrigée), l'acceptation échoue avec un message
  et la demande reste en attente pour être refusée.

## Conception

### Rôles et autorisations

- Politique `Gerant` (admin) : inchangée.
- Nouvelle politique `Atelier` = rôle `gerant` **ou** `employe` : routes atelier et caisse.
- Routes admin seulement : comptes, décisions sur les demandes, corrections directes.
- `/api/gerant/passages` et la caisse passent sous la politique `Atelier` (les URL peuvent rester ou devenir `/api/atelier/...` :
  au constructeur, en gardant le client Blazor cohérent).

### Domaine (`AounAuto.Domain/Caisse/`)

- `enum ColonneDepense { Lavage = 1, Mecanique = 2, Detailing = 3, Commun = 4 }` (mêmes valeurs que `TypePoste`).
- `Depense` : `Guid Id`, `DateOnly Jour`, `Libelle` (obligatoire, 200 car. max), `Montant` (> 0), `Colonne`, `CreeLe`, `CreeePar`.
- `ClotureCaisse` : `DateOnly Jour` (clé), `FermeeLe`, `FermeePar`, recettes par poste, `NombreVoitures`, dépenses par colonne.
- `DemandeCorrection` : `Guid Id`, `DateOnly Jour`, `TypeCorrection` (`AjoutDepense`, `ModificationDepense`, `SuppressionDepense`,
  `CorrectionPassage`), cible (`DepenseId?` / `PassageId?`), valeurs proposées (`Libelle?`, `Montant?`, `Colonne?`, `Poste?`),
  `Motif` (obligatoire), `DemandeePar`, `DemandeeLe`, `Statut` (`EnAttente`, `Acceptee`, `Refusee`), `TraiteePar?`, `TraiteeLe?`.
- `CalculCaisse` (pur) : résumé à partir des recettes `(TypePoste, montant)`, des dépenses `(ColonneDepense, montant)` et du taux de
  TVA. Sert à l'affichage et à l'instantané. Arrondis à 3 décimales, `MidpointRounding.AwayFromZero`.

### Atelier

- « Payée » seulement depuis « prête », en une requête conditionnelle (double clic sans effet). Une voiture payée ne change plus
  d'étape, sauf l'admin qui peut la remettre à « prête » (paiement annulé, `PayeeLe` vidé).
- Admin : `PUT …/passages/{id}/correction` `{ montantTtc, poste }` sur une voiture payée.

### Caisse (API)

- `GET caisse/{jour}` : colonnes, totaux, TVA, recettes (détail), dépenses, état (ouverte / fermée + heure + par qui), total à la
  fermeture et écart, à encaisser, demandes du jour. Jour futur → 400.
- Dépenses : `POST caisse/{jour}/depenses`, `PUT caisse/depenses/{id}`, `DELETE caisse/depenses/{id}`.
  Admin : toujours. Comptoir : seulement jour = aujourd'hui et caisse non fermée, sinon 403 avec le message
  « Envoyez une demande de correction ».
- `POST caisse/{jour}/fermeture` : jour ≤ aujourd'hui ; déjà fermé → 409. Un jour passé non fermé peut être fermé.
- Demandes : `POST caisse/demandes` (comptoir ou admin), `GET caisse/demandes?statut=EnAttente`,
  `POST caisse/demandes/{id}/accepter` et `/refuser` (admin). Accepter applique la correction dans la même transaction.
- Nouvelle demande → alerte WhatsApp à l'admin (`Comptes:TelephoneGerant`) avec un **modèle Meta à faire valider**
  (`demande_correction_caisse`) ; si l'envoi échoue, la demande reste visible dans l'appli (journalisé, pas d'erreur pour le comptoir).

### Comptes (admin)

- `GET /api/gerant/comptes`, `POST /api/gerant/comptes` `{ telephone, nom }` → rôle `employe`, `PUT /api/gerant/comptes/{id}/actif`.
  Un compte désactivé ne peut plus demander de code ni se connecter. L'admin ne peut pas se désactiver.

### Base

Tables `Depenses`, `CloturesCaisse`, `DemandesCorrection` ; migration EF Core.

### Interface

- Page `/caisse` (admin + comptoir), pensée téléphone :

```
Caisse — mercredi 09/12        [< jour] [jour >]
┌ Lavage + detailing ┐┌ Mécanique ┐┌ Commun ┐
│ Recettes  420,000  ││ 310,000   ││   —    │
│ Dépenses   35,500  ││  80,000   ││ 25,000 │
│ Bénéfice  384,500  ││ 230,000   ││-25,000 │
Bénéfice du jour : 589,500 DT  (TVA incluse : 117,647 DT)
Dépenses   [+ Ajouter : libellé, montant, colonne]
Recettes (5 voitures)
À encaisser (2) : 123 TU 4567 · Ali · 45,000 DT · prête depuis 08/12
[ Fermer la caisse ]  (confirmation)
```

  Jour fermé : bandeau « Caisse fermée à 19:42 par … », « Total à la fermeture » et « Modifié après fermeture » si écart.
  Comptoir sur un jour passé ou fermé : boutons « Demander une correction » au lieu de modifier.
- Page `/demandes` (admin) : demandes en attente, avec avant / après et motif, boutons Accepter / Refuser.
- Page `/comptes` (admin) : liste, création, désactivation.
- Accueil : le comptoir voit Atelier et Caisse ; l'admin voit en plus Demandes (compteur), Comptes.

## Laissé au constructeur

Noms exacts des DTO et des URL, découpage des composants Razor, messages d'erreur, organisation des tests (conventions de
`AtelierApiTests` et `tests/AounAuto.Tests/Domain`).
