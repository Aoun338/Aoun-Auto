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

## Cible technique proposée (non encore validée par Oussama)

- Next.js + PostgreSQL (Supabase), hébergement Vercel, application installable (PWA).
- API Claude pour les agents (chaque agent = Claude + outils précis : lire le planning, réserver, chercher un prix, envoyer un message).
- WhatsApp Cloud API (Meta) avec un numéro dédié.
- Paiement : lien Konnect ou Flouci, ou paiement sur place.
- Avis : lien vers la fiche Google Business Profile.
- Tâches programmées : page du matin à 7h, demandes d'avis le lendemain, relances hebdomadaires.
- Ordre d'installation conseillé : Rendez-vous → Suivi + paiement → Devis → Page du matin → les 4 autres.

## Ce qui manque

- Vrais paramètres du garage (postes, horaires, services, tarifs).
- Backend, base de données, comptes utilisateurs et rôles (gérant / employé).
- Intégrations réelles : WhatsApp Business, paiement, Google.
- Agents réels (LLM) à la place des règles et des messages simulés.
- Profils et rôles, catalogue modifiable (forfaits, options, abonnements), fidélité, messagerie client, applis mobiles.
- Tests, README, structure de projet (package.json, etc.).

## Conventions de travail

- Langue : **français** pour l'interface, les messages clients et les échanges avec Oussama.
- Interface pensée d'abord pour le téléphone.
- Branches : `main` = état stable ; travail sur `ameliorations` (ou une branche dédiée), jamais directement sur `main`.
- Ne jamais envoyer de vrais messages (WhatsApp, e-mail) ni engager de paiement sans validation explicite.
