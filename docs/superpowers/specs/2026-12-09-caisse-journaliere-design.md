# Caisse journalière — conception

Date : 09/12/2026. Demandée par Oussama (priorité 2 après WhatsApp).

## Pourquoi

Le soir, à la fermeture, le gérant veut **fermer la caisse** : voir le total encaissé du jour, **noter toutes les dépenses**, et
**séparer les services** pour connaître le **bénéfice de chacun**. Le but à long terme : des **statistiques pour prendre des
décisions** (quel service rapporte vraiment).

Le garage n'a pas encore ouvert ; il n'y a pas d'historique à reprendre.

## Ce qui existe

- `Passage` (atelier) : `MontantTtc`, `Poste` (`Lavage`, `Detailing`, `Mecanique`), `Etape` (Reçue → En cours → Prête → Payée),
  `PayeeLe`. Le paiement d'une voiture = passage à « payée ».
- Aujourd'hui `PUT /api/gerant/passages/{id}/etape` accepte n'importe quelle étape depuis n'importe quelle étape, y compris
  « payée » sans montant, retour arrière depuis « payée », et `PayeeLe` réécrit à chaque appel. L'écran ne propose « Payée »
  que depuis « Prête ».
- Fuseau : `HeureTunisie` (UTC+1 fixe) dans `AounAuto.Domain/RendezVous/RendezVous.cs`.
- Montants : `decimal(10,3)`, TTC. TVA du garage : `ReglagesGarage.TauxTva`.
- Rôles : seul le gérant a des écrans (politique `Gerant`).

## Objectifs

1. **Recettes du jour** = voitures dont le **jour de caisse** est ce jour, montant `MontantTtc`, par poste. Le jour de caisse est fixé au
   passage à « payée » : le jour (heure de Tunis) de `PayeeLe`, ou le lendemain si la caisse de ce jour est déjà fermée (voir 6).
2. **Dépenses du jour** saisies par le gérant : montant TTC, libellé, et une **colonne** : Lavage, Detailing, Mécanique ou **Commun**
   (loyer, électricité, eau, internet…).
3. **Résumé par colonne affichée** :
   - « Lavage + detailing » (postes Lavage et Detailing),
   - « Mécanique »,
   - « Commun » (dépenses seulement).
   Pour chacune : recettes, dépenses, bénéfice. Puis **bénéfice global** = total recettes − total dépenses (commun compris).
   TVA incluse affichée à titre indicatif : `recettes × taux / (1 + taux)`, arrondie à 3 décimales.
4. **À encaisser** : voitures à l'étape « prête » (pas encore payées), avec client, immatriculation, montant et date « prête ».
   C'est l'état actuel, pas un chiffre du jour. Le client peut revenir payer plus tard : l'argent compte **le jour où il paie**.
5. **Fermer la caisse** d'un jour : enregistre les totaux (instantané). Après fermeture, les dépenses de ce jour ne peuvent plus être
   ajoutées, modifiées ni supprimées. Le résumé d'un jour fermé affiche l'instantané.
6. **Payée après fermeture** : si une voiture est marquée payée alors que la caisse du jour est déjà fermée, elle compte dans la
   **caisse du lendemain** (comme une vraie caisse : ce qui rentre après la fermeture va sur la journée suivante). Elle apparaît dans
   les recettes du lendemain avec la mention « payée hier après fermeture ». Le chiffre fermé ne change jamais, et aucun encaissement
   n'est perdu ni compté deux fois. *(Choix de Claude, à confirmer par Oussama.)*
7. Données gardées **par poste exact** (3 postes + commun) pour les statistiques futures, même si l'écran regroupe en deux colonnes.

## Non-objectifs (pour plus tard)

- Mode de paiement (espèces, carte, virement, D17/Flouci), comptage du tiroir, fond de caisse, écart de caisse.
- Écran de statistiques (mois, année, graphiques). Les données sont prêtes pour lui ; ce sera une étape suivante.
- Ventes sans voiture (produits), acomptes, remboursements, paiement partiel.
- Rouvrir une caisse fermée.
- Accès employé.

## Anti-objectifs

- Un jour fermé dont le chiffre change sans que le gérant le voie.
- Un client compté deux fois, ou une voiture payée comptée sans montant.

## Approches étudiées

- **A. Journal des encaissements** : une ligne « encaissement » écrite au passage à « payée », rattachée à la caisse ouverte ; jour fermé
  figé, extensible (modes de paiement, produits). Plus de code.
- **B. Calcul direct depuis l'atelier** (**choisie par Oussama**) : recettes recalculées depuis les passages payés du jour, dépenses dans
  leur table, instantané enregistré à la fermeture. Moins de code. Oussama l'a choisie parce qu'un client peut ne pas payer sur place
  et revenir plus tard : il veut que la recette soit celle du jour où il paie, à partir de l'atelier. Le risque de B (jour fermé qui
  bouge) est couvert par l'instantané + le report au lendemain d'un paiement fait après la fermeture.

## Règles décidées avec Oussama

- Séparation en deux services : lavage (avec detailing) / mécanique. Stockage par poste exact (proposé par Claude, non contredit).
- Dépenses rattachées à un service, plus une colonne « Commun » (option 1 choisie).
- Mode de paiement, comptage du tiroir : pas maintenant (proposé par Claude, non contredit).
- Seul le gérant note les dépenses et ferme la caisse ; heure de Tunis ; montants TTC (proposés par Claude, non contredits).

## Conception

### Domaine (`AounAuto.Domain/Caisse/`)

- `enum ColonneDepense { Lavage = 1, Mecanique = 2, Detailing = 3, Commun = 4 }` — mêmes valeurs que `TypePoste` pour les trois postes.
- `Depense` : `Guid Id`, `DateOnly Jour`, `string Libelle` (obligatoire, 200 caractères max, nettoyé), `decimal Montant` (> 0, 3 décimales),
  `ColonneDepense Colonne`, `DateTimeOffset CreeLe`. Création / modification par méthodes qui vérifient les règles.
- `ClotureCaisse` : `DateOnly Jour` (clé), `DateTimeOffset FermeeLe`, recettes `RecettesLavage`, `RecettesDetailing`, `RecettesMecanique`,
  `NombreVoitures`, dépenses `DepensesLavage`, `DepensesDetailing`, `DepensesMecanique`, `DepensesCommunes`.
- `CalculCaisse` (pur, testé sans base) : à partir des recettes `(TypePoste, montant)`, des dépenses `(ColonneDepense, montant)` et du taux
  de TVA, produit le résumé : trois colonnes affichées (recettes, dépenses, bénéfice), totaux, bénéfice global, TVA incluse.
  Sert aussi à construire l'instantané.
- `HeureTunisie` : ajouter si besoin une aide « début / fin d'un jour en UTC ».

### Atelier : règles de paiement durcies

`PUT /api/gerant/passages/{id}/etape` avec `Payee` :
- seulement depuis « prête » (donc montant déjà fixé) ; sinon 400 « La voiture doit être prête avant d'être payée. » ;
- en une requête SQL conditionnelle (`ExecuteUpdate … where Etape == Prete`), comme « prête » : un double clic ne réécrit pas `PayeeLe` ;
- la même requête écrit `JourCaisse` (nouvelle colonne `DateOnly?` de `Passage`, indexée) : aujourd'hui (Tunis), ou demain si la caisse
  d'aujourd'hui est fermée ;
- une voiture payée ne change plus d'étape (400). Le montant est déjà bloqué après « prête » (code actuel) et le poste n'est
  modifiable nulle part : une recette ne bouge plus après paiement ;
- « prête » exige déjà un montant (code actuel) : une voiture payée a toujours un montant.

### API (`AounAuto.Api/Gerant/CaisseEndpoints.cs`, politique `Gerant`)

- `GET /api/gerant/caisse/{jour}` (`yyyy-MM-dd`) → résumé : colonnes, totaux, TVA incluse, liste des recettes (immatriculation, client,
  poste, montant, heure, mention « payée hier après fermeture »), liste des dépenses, état (`ouverte` / `fermee` + `fermeeLe`), et la liste
  **à encaisser** (état actuel). Jour futur → 400.
- `POST /api/gerant/caisse/{jour}/depenses` `{ libelle, montant, colonne }` → 201. Jour futur ou fermé → 400 / 409.
- `PUT /api/gerant/caisse/depenses/{id}` et `DELETE /api/gerant/caisse/depenses/{id}` : refusés (409) si le jour de la dépense est fermé.
- `POST /api/gerant/caisse/{jour}/fermeture` → 200 avec le résumé. Jour futur → 400. Déjà fermé → 409 (rien ne change). Un jour passé
  non fermé peut être fermé (oubli la veille). Deux fermetures simultanées : la clé primaire `Jour` garantit une seule ligne.
- Jour fermé : colonnes et totaux = instantané. Le montant et le poste d'une voiture payée ne changent plus : l'instantané et la liste
  détaillée restent cohérents, et l'instantané est la source des statistiques futures.
- Dépenses d'un jour passé encore ouvert (oubli la veille) : autorisées tant qu'il n'est pas fermé.
- Arrondis : 3 décimales, `MidpointRounding.AwayFromZero`. Colonne « Commun » : recettes affichées « — ».
- Heure : `TimeProvider` injecté, comme le reste de l'API (tests avec horloge fixe).

### Base

Tables `Depenses` (index sur `Jour`) et `CloturesCaisse`, colonne `Passages.JourCaisse` ; migration EF Core. Le garage n'a pas
ouvert : la migration remplit `JourCaisse` des passages déjà payés avec le jour (Tunis) de `PayeeLe`.

### Interface (`AounAuto.UI/Pages/Caisse.razor`, `/caisse`, gérant)

Pensée téléphone, MudBlazor comme les autres pages :

```
Caisse — mercredi 09/12        [< jour] [jour >]
┌ Lavage + detailing ┐┌ Mécanique ┐┌ Commun ┐
│ Recettes  420,000  ││ 310,000   ││   —    │
│ Dépenses   35,500  ││  80,000   ││ 25,000 │
│ Bénéfice  384,500  ││ 230,000   ││-25,000 │
Bénéfice du jour : 589,500 DT  (TVA incluse : 117,647 DT)
Dépenses   [+ Ajouter : libellé, montant, colonne]
 - Produits lavage   35,500  Lavage      [modifier] [suppr.]
Recettes (5 voitures)
À encaisser (2) : 123 TU 4567 · Ali · 45,000 DT · prête depuis 08/12
[ Fermer la caisse ]  (confirmation)
```

Jour fermé : bandeau « Caisse fermée à 19:42 », formulaire et boutons de dépense masqués.
Carte « Caisse » ajoutée à l'accueil du gérant.

## Laissé au constructeur

Noms exacts des DTO, découpage des composants Razor, messages d'erreur exacts, organisation des tests (mêmes conventions que
`AtelierApiTests` et `tests/AounAuto.Tests/Domain`).
