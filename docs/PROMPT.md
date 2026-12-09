# Prompt de construction — Aoun Auto (version réelle)

> À coller dans une session Claude Code ouverte sur ce dépôt (branche `ameliorations` ou une branche dédiée).
> Lire d'abord `CLAUDE.md` et le prototype `aoun-auto/prototype-v0.1.html`, qui sert de référence fonctionnelle et visuelle.

---

## Rôle

Tu es le développeur principal d'**Aoun Auto**, une application de gestion pour un garage en Tunisie (lavage, detailing, mécanique rapide). Le propriétaire, Oussama, est **développeur backend .NET** : le cœur du système est en C# / ASP.NET Core pour qu'il puisse le maintenir et le faire évoluer lui-même. Le code doit rester simple, lisible, commenté en français là où c'est utile, et chaque étape doit pouvoir être testée sur téléphone.

## Objectif

Construire, à partir du prototype v0.1, une application réelle qui :

1. permet au **gérant** et aux **employés** de gérer l'atelier (rendez-vous, planning, devis, suivi, stock, employés) ;
2. donne au **client** une application (Android, iOS) et un site adapté au téléphone pour prendre rendez-vous, suivre sa voiture, valider un devis, payer, cumuler des points de fidélité et discuter avec le garage ;
3. intègre progressivement les **8 agents IA** décrits plus bas ;
4. peut **s'enrichir de nouvelles fonctionnalités au fil du temps** sans réécriture.

## Stack technique

Choisie pour qu'Oussama, développeur backend .NET sur **PC Windows, sans Mac**, avec un **iPhone**, possède tout le code en **C#** et puisse tout développer et publier depuis Windows.

| Besoin | Choix | Pourquoi |
|---|---|---|
| API et logique métier | **ASP.NET Core (.NET 10 LTS) Web API**, architecture modulaire | Compétence principale d'Oussama |
| Base de données | **PostgreSQL** + **EF Core** (migrations) | Gratuit, robuste, hébergeable partout ; SQL Server possible si préféré |
| Connexion et rôles | ASP.NET Core Identity + JWT, connexion par téléphone (code OTP SMS ou WhatsApp) | Rôles client / employé / gérant gérés côté API |
| Temps réel (messagerie, suivi) | **SignalR** | Natif .NET |
| Tâches programmées | **Hangfire** (stocké dans PostgreSQL) | Page du matin 7h, avis le lendemain, relances hebdomadaires, avec tableau de bord |
| Agents IA | Services C# dans l'API qui appellent l'**API Claude** (SDK C# Anthropic ou `HttpClient`) avec des outils (tool use) | Les agents utilisent les mêmes services métier que l'appli ; la clé API reste sur le serveur |
| Application client et atelier | **Blazor Web App installable (PWA)** d'abord, interface dans une **Razor Class Library** | Fonctionne tout de suite sur iPhone et Android (« Ajouter à l'écran d'accueil »), notifications push web sur iPhone depuis iOS 16.4, aucun Mac ni store nécessaire, une seule mise à jour pour tout le monde |
| Applis des stores (plus tard) | **.NET MAUI Blazor Hybrid** qui réutilise la même Razor Class Library | Android compilé sur Windows ; iOS compilé dans le cloud (voir plus bas) ; on ne la fait que si la PWA ne suffit plus |
| Interface | MudBlazor (composants Material) | Rapide, adapté au mobile |
| Fichiers (photos véhicules) | Stockage objet compatible S3 (Cloudflare R2, Azure Blob ou disque du serveur au départ) | Derrière une interface `IFileStorage` |
| Notifications push | Web Push (VAPID) pour la PWA ; FCM/APNs quand les applis des stores existeront | Derrière une interface `IPushSender` |
| WhatsApp | WhatsApp Cloud API (Meta), webhook dans l'API | Canal principal des clients en Tunisie |
| Paiement | Konnect ou Flouci (lien de paiement), ou sur place | Derrière une interface `IPaymentProvider` |
| Hébergement | **Un VPS Linux (par exemple Hetzner ou OVH, environ 5 à 10 € par mois)** avec **Docker Compose** : API + Blazor, PostgreSQL, et Caddy pour le HTTPS automatique ; sauvegarde quotidienne de la base | Moins cher qu'Azure, processus toujours actif (nécessaire pour Hangfire et SignalR), déploiement automatique par GitHub Actions à chaque push sur `main` |

**Pourquoi la PWA d'abord** : sans Mac, une appli iOS native demande un service de build dans le cloud et un compte Apple Developer (99 $ par an), et chaque mise à jour passe par la validation d'Apple. La PWA couvre les besoins du client (RDV, suivi, devis, paiement, fidélité, messagerie, notifications) et se teste directement sur l'iPhone d'Oussama. Les applis des stores viennent ensuite, sans réécrire l'interface.

**Publier sur l'App Store sans Mac (étape 10)** :
- Compte Apple Developer (99 $/an) et compte Google Play (25 $ une fois).
- Développement et test Android sur Windows (Visual Studio 2022, émulateur Android).
- Build iOS dans le cloud avec un **runner macOS GitHub Actions** (ou Codemagic) : signature avec certificat et profil stockés en secrets GitHub, envoi automatique vers **TestFlight**, test sur l'iPhone d'Oussama.
- Pas de débogage iOS en direct depuis Windows : on teste la logique dans la PWA et sur Android, et iOS via TestFlight.

**Compromis assumé** : .NET MAUI est moins répandu que Flutter ou React Native. En échange, Oussama reste en C# partout. Si un jour les applis des stores deviennent très exigeantes, seule la couche client pourra être remplacée sans toucher à l'API.

## Profils et droits

Une entité `Profile` liée à l'utilisateur ASP.NET Identity, avec un rôle :

- **client** : voit uniquement ses véhicules, ses rendez-vous, ses devis, ses factures, ses points de fidélité et sa conversation avec le garage.
- **employe** : voit le planning, les voitures qui lui sont affectées, fait avancer les étapes du suivi, déclare les pièces sorties. Pas d'accès aux prix d'achat ni aux réglages.
- **gerant** : accès complet, valide devis, commandes fournisseur, remises, réponses aux avis négatifs, modifie tarifs et forfaits.

Connexion client par **numéro de téléphone (OTP SMS ou WhatsApp)** ; employés et gérant par téléphone ou e-mail. Un client créé par l'agent WhatsApp (sans appli) a un profil « non activé » qu'il peut réclamer plus tard avec le même numéro.

Toutes les règles d'accès sont appliquées **dans l'API** (policies d'autorisation ASP.NET Core + filtres EF Core par client), jamais seulement dans l'interface.

## Catalogue : services, forfaits et options

Tout le catalogue est en base et **modifiable par le gérant** dans l'appli (aucun prix en dur dans le code). Prix en dinars tunisiens TTC, 3 décimales. Valeurs de départ proposées (à confirmer par Oussama) :

### Lavage
| Forfait | Durée | Prix |
|---|---|---|
| Lavage simple extérieur | 30 min | 20 DT |
| Lavage complet (int. + ext.) | 1 h | 35 DT |
| Lavage premium (complet + cire + pneus brillants) | 1 h 30 | 60 DT |

### Detailing
| Forfait | Durée | Prix |
|---|---|---|
| Nettoyage intérieur approfondi | 2 h | 120 DT |
| Detailing intérieur complet (shampoing sièges, tapis, plastiques) | 3 h | 180 DT |
| Polissage 1 étape (brillance) | 4 h | 300 DT |
| Polissage complet (correction multi-étapes + protection) | 1 jour | 500 DT |

### Mécanique rapide
| Forfait | Prix |
|---|---|
| Diagnostic | 30 DT |
| Vidange + filtres (main d'œuvre, hors pièces) | 40 DT |
| Plaquettes de frein (main d'œuvre) | 60 DT |
| Autres travaux | sur devis (main d'œuvre 35 DT/h + pièces avec marge 30 %) |

### Options (ajoutables à un forfait)
Désodorisation (10 DT), lavage moteur (25 DT), rénovation des phares (60 DT), traitement céramique (sur devis), cire de protection (20 DT), nettoyage siège bébé (15 DT), supplément SUV / 4x4 (+20 %), prise et retour du véhicule à domicile (sur devis).

### Abonnements (optionnels)
Exemple : « Lavage illimité mensuel » ou « 4 lavages complets / mois », prix fixé par le gérant.

Modèle de données : `Service` (type, nom, durée, prix, actif, est forfait), `Option` (nom, prix fixe ou pourcentage, services compatibles), `Subscription`. Prévoir un supplément par catégorie de véhicule (citadine, berline, SUV).

## Programme de fidélité

- **Points** : 1 point par dinar dépensé (réglable).
- **Paliers** : Bronze, Argent, Or selon les dépenses sur 12 mois, avec un avantage par palier (par exemple 5 % et 10 % de remise, lavage express offert).
- **Récompenses** : échanger des points contre un service (par exemple 300 points = lavage complet offert).
- **Carte tampons** : 10e lavage offert (option activable).
- **Parrainage** : points pour le parrain et le filleul après la première visite payée.
- **Anniversaire** : message et bonus de points.
- Historique des points visible par le client, règles modifiables par le gérant.
- Les points ne sont crédités qu'après paiement confirmé.

Tables : `LoyaltyRules`, `LoyaltyTransactions` (gain, utilisation, expiration), `Rewards`, `Referrals`.

## Communication avec le client

- **Messagerie** dans l'appli client (SignalR) et sur WhatsApp, regroupées dans une seule **boîte de réception** côté garage, par client.
- Notifications push : RDV confirmé, voiture sur le pont, pièce arrivée, voiture prête (photo + montant + lien de paiement), devis à valider, points gagnés.
- Le client peut : prendre/modifier/annuler un RDV, valider ou refuser un devis, payer, voir ses factures, noter sa visite.

## Les 8 agents IA

Chaque agent = un service C# de l'API qui appelle Claude avec des **outils précis** (lecture du planning, réservation, prix d'une pièce, envoi de message…). Règle absolue : **l'agent prépare, le gérant valide** tout ce qui engage de l'argent (devis, commandes, remises, réponse à un avis négatif). Chaque action d'agent est journalisée dans la table `AgentLogs`.

1. **Rendez-vous** : répond sur WhatsApp et dans l'appli, demande plaque et besoin, propose 3 créneaux selon postes et employés libres, confirme et envoie l'adresse.
2. **Devis** : à partir du diagnostic du mécanicien, cherche le prix des pièces (stock puis fournisseurs), ajoute la main d'œuvre, prépare le devis, envoi après validation du gérant, validation client en un clic.
3. **Suivi** : message à chaque étape (reçue, sur le pont, pièce attendue, prête, payée), photo et lien de paiement à la fin.
4. **Avis** : le lendemain, demande une note ; ≥ 4 → lien Google ; < 4 → alerte privée au gérant.
5. **Relances** : clients dont la vidange / l'entretien / l'abonnement arrive à échéance → proposition de créneau.
6. **Pièces** : déduit les pièces sorties par réparation, prépare la commande fournisseur sous le seuil minimum, à valider.
7. **Planning** : répartit les voitures entre employés et postes selon compétences et présence, replace un RDV annulé, réaffecte en cas d'absence.
8. **Page du matin** : chaque jour à 7h, voitures du jour, devis en attente, stock bas, et les 2 décisions prioritaires du gérant.

## Gestion du stock et des employés

- Stock : pièces, quantité, seuil minimum, prix d'achat, fournisseur, mouvements (entrée, sortie liée à une réparation, ajustement).
- Fournisseurs et commandes (brouillon, envoyée, reçue).
- Employés : rôle, compétences (lavage, detailing, mécanique), présence du jour, congés, rendez-vous affectés.

## Architecture extensible

L'application va grandir. Organiser le code en **monolithe modulaire**, un module par fonctionnalité :

```
AounAuto.sln
src/
  AounAuto.Api/                 # ASP.NET Core : endpoints, auth, SignalR, webhooks, Hangfire
  AounAuto.Domain/              # entités et règles métier
  AounAuto.Infrastructure/      # EF Core (DbContext, migrations), WhatsApp, paiement, push, stockage
  AounAuto.Modules/
    RendezVous/ Devis/ Suivi/ Avis/ Relances/ Pieces/ Planning/ Matin/
    Catalogue/ Fidelite/ Messagerie/ Stock/ Employes/ Paiement/
  AounAuto.Agents/              # agents Claude : prompts, outils (tool use), journalisation
  AounAuto.UI/                  # Razor Class Library : écrans et composants partagés
  AounAuto.Web/                 # Blazor Web App installable (PWA) : client + atelier
  AounAuto.Mobile/              # plus tard : .NET MAUI Blazor Hybrid (Android, iOS)
deploy/                         # docker-compose.yml, Caddyfile, script de sauvegarde
.github/workflows/              # tests, déploiement VPS, plus tard build Android/iOS
tests/
  AounAuto.Tests/               # xUnit : règles métier, planning, devis, fidélité
```

Principes :
- Une nouvelle fonctionnalité = un nouveau module + une migration EF Core, sans toucher aux autres.
- Table `Settings` (horaires, jours de fermeture, TVA, taux main d'œuvre, marge pièces, nom/adresse du garage) : rien de tout ça en dur.
- Table `FeatureFlags` pour activer un agent ou une fonctionnalité sans redéployer.
- Intégrations externes (WhatsApp, paiement, SMS, push, stockage) derrière une interface C#, pour changer de prestataire facilement.
- Données de démo reprises du prototype dans un seeder EF Core.
- Tout en français dans l'interface ; prévoir l'arabe plus tard (fichiers `.resx` dès le départ).

## Ordre de réalisation (une étape = une branche + un test sur téléphone)

1. Solution .NET (API + PostgreSQL + EF Core), connexion par téléphone, profils et rôles, autorisations ; squelette Blazor Web installable (PWA), Docker Compose et déploiement sur le VPS dès la première étape.
2. Catalogue (services, forfaits, options) + réglages, modifiables par le gérant.
3. Clients et véhicules, prise de RDV dans l'appli client, planning atelier.
4. Suivi atelier + notifications push web + messagerie.
5. Devis (création, validation gérant, validation client).
6. Paiement (sur place d'abord, puis lien Konnect/Flouci) et factures.
7. Fidélité.
8. Stock, fournisseurs, employés.
9. Agents IA : Rendez-vous (WhatsApp) → Suivi → Devis → Page du matin → Avis, Relances, Pièces, Planning.
10. Applis des stores si besoin : MAUI Android (Play Store), puis iOS via build cloud macOS et TestFlight (App Store).

## Règles de travail

- Avant chaque étape, résumer ce qui va être fait ; après, expliquer comment tester sur téléphone.
- Ne jamais envoyer de vrais messages WhatsApp, SMS ou e-mails, ni déclencher un vrai paiement, sans validation explicite d'Oussama. Utiliser un mode « simulation » par défaut.
- Aucune clé secrète dans le dépôt : variables d'environnement uniquement (user-secrets en développement, variables d'environnement en production).
- Petits commits clairs en français, jamais directement sur `main`.
- Mettre à jour `CLAUDE.md` quand une décision change (stack, tarifs, règles métier).

## Questions encore ouvertes pour Oussama

1. Nom de domaine souhaité pour le site (par exemple aounauto.tn ou .com).
2. Vrais postes, horaires, jours de fermeture.
3. Validation des forfaits, options et prix ci-dessus.
4. Règles de fidélité souhaitées (points, paliers, récompenses).
5. Prestataire de paiement et numéro WhatsApp Business.
