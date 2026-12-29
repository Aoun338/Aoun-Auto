# Front client Aoun Auto

Appli des clients (réservation, suivi de la voiture, carte fidélité), en Next.js + Tailwind.
Elle parle à l'API .NET existante. Le Blazor reste l'outil du gérant et du comptoir.

## Lancer en local

1. Démarrer l'API .NET (par défaut sur `http://localhost:5280`).
2. Dans ce dossier :

```
npm install
npm run dev
```

Toutes les requêtes `/api/...` sont relayées vers l'API : pas de CORS à régler.
Pour une autre adresse d'API, définir `API_URL` **avant** `npm run build` (elle est lue au moment du build).

```
API_URL=http://localhost:5290 npm run build
API_URL=http://localhost:5290 npm start
```

## Vérifications

```
npm run lint
npx tsc --noEmit
npm test
npm run build
```

## Règles

- Connexion par code WhatsApp (en développement, l'API renvoie le code et l'écran l'affiche en « Mode test »).
- Le client choisit marque et modèle ; le gabarit (et donc le prix) vient du catalogue des modèles côté API. Modèle inconnu : gabarit et prix à confirmer par le garage.
- Aucun prix n'est écrit dans le front : tout vient de la grille du garage, sinon « Prix à confirmer » ou « Sur devis ».
- Paiement sur place, en espèces uniquement.
- Photos : sous licence, plaques floutées, marquées « Photo d'illustration » (crédits sur `/credits`).
- Page d'accueil `/` : publique pour un visiteur (`accueil-public.tsx`), espace client pour un client connecté (`accueil-client.tsx`). Prestations (`/api/prestations`), offres actives (`/api/offres`), horaires, adresse et WhatsApp (`/api/garage`) viennent de la base ; une donnée absente n'est pas affichée. Aucun avis ni chiffre inventé.
- `/reserver?prestation=cle` coche la prestation ; `/connexion?retour=/page` ramène à la page demandée (chemins du site seulement).
- Accueil au garage : le QR code du comptoir ouvre `/arrivee` ; l'affiche à imprimer est sur `/affiche` (l'ouvrir depuis l'adresse publique du site).
- Notifications : `public/sw.js` affiche les notifications envoyées par l'API (Web Push). Sur iPhone, seulement depuis l'appli ajoutée à l'écran d'accueil.
- Chat : `src/components/chat` et `src/lib/chat.ts`, présent sur toutes les pages sauf `/affiche` et `/devis`. Une page qui porte son propre bouton « Aide » (barre du bas ou `BoutonAide`) s'ajoute à `AIDE_INTEGREE`.
- Téléphone d'abord : voir `docs/version-telephone.md` à la racine du dépôt.
