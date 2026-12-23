# Développer et tester Aoun Auto sur le PC

Guide pour lancer l'application sur le PC Windows et l'installer sur un iPhone pour la tester.

## Ce qu'il faut sur le PC

- **SDK .NET 10** : `dotnet --list-sdks` doit afficher une version `10.x`.
  Si la commande ne montre que la 8, terminer `winget install Microsoft.DotNet.SDK.10`
  (accepter la fenêtre Windows d'autorisation), puis rouvrir le terminal.
- **Docker Desktop** démarré (pour PostgreSQL et pour les tests).
- **VS Code** avec l'extension **C# Dev Kit**.

## 1. Démarrer la base de données

```powershell
docker compose -f deploy/docker-compose.dev.yml up -d
```

PostgreSQL d'Aoun Auto écoute sur le port **5440** (les ports 5432 et 5433 sont déjà pris sur ce PC).

## 2. Les secrets de développement (une seule fois)

Stockés hors du dépôt avec `dotnet user-secrets` :

```powershell
dotnet user-secrets set "ConnectionStrings:AounAuto" "Host=localhost;Port=5440;Database=aounauto;Username=aoun;Password=aoun_dev" -p src/AounAuto.Api
dotnet user-secrets set "Jwt:Cle" "<une longue phrase secrète de 32 caractères ou plus>" -p src/AounAuto.Api
dotnet user-secrets set "Comptes:TelephoneGerant" "+21622791940" -p src/AounAuto.Api
dotnet user-secrets set "Comptes:NomGerant" "Oussama" -p src/AounAuto.Api
```

Pour voir ce qui est déjà défini : `dotnet user-secrets list -p src/AounAuto.Api`.

## 3. Lancer l'API et l'appli

```powershell
dotnet run --project src/AounAuto.Api --urls http://localhost:5280
```

- Appli du gérant : http://localhost:5280 (connexion avec le numéro du gérant ; en mode test, le code s'affiche à l'écran).
- Documentation de l'API : http://localhost:5280/scalar
- La base est créée et mise à jour automatiquement au démarrage.

## 4. Lancer les tests

```powershell
dotnet test
```

Les tests démarrent leur propre PostgreSQL jetable dans Docker.

## 5. Ouvrir l'appli sur l'iPhone (tunnel HTTPS)

iOS n'installe une appli web que si elle est servie en HTTPS. Le tunnel Microsoft Dev Tunnels donne une adresse HTTPS fixe et gratuite vers le PC.

Une seule fois :

```powershell
winget install Microsoft.devtunnel
devtunnel user login
devtunnel create aoun-auto
devtunnel port create aoun-auto -p 5280
```

> **Sécurité :** ne pas ajouter `--allow-anonymous`. En développement, le code de connexion s'affiche à l'écran (mode simulation) : un tunnel ouvert à tous donnerait l'accès gérant à quiconque connaît l'adresse et ton numéro. Sans cette option, Safari demande de se connecter avec le même compte Microsoft ou GitHub que `devtunnel user login` avant d'ouvrir l'appli. Couper le tunnel (Ctrl+C) après chaque session de test.

À chaque session de test (l'API doit tourner, étape 3) :

```powershell
devtunnel host aoun-auto
```

La commande affiche une adresse du type `https://xxxx-5280.euw.devtunnels.ms`.

Sur l'iPhone :

1. Ouvrir cette adresse dans **Safari**.
2. Se connecter au tunnel avec le compte Microsoft ou GitHub (une fois), puis à l'appli avec le numéro du gérant et le code affiché.
3. Bouton **Partager** → **Sur l'écran d'accueil** → **Ajouter**.
4. L'appli « Aoun Auto » apparaît sur l'écran d'accueil et s'ouvre en plein écran.

Test attendu : un prix modifié sur l'iPhone apparaît sur le PC dans http://localhost:5280/api/catalogue/services.

## 6. WhatsApp et l'agent

### Tester l'agent sans Meta (sur le PC)

L'agent utilise **Ollama** sur le PC par défaut (`Agent:Modele = ollama`, modèle `llama3.1`), et WhatsApp est en **simulation** : rien n'est envoyé.

```powershell
dotnet user-secrets set "WhatsApp:SecretApp" "secret-local-de-dev" -p src/AounAuto.Api
dotnet user-secrets set "WhatsApp:JetonVerification" "aoun-verif-local" -p src/AounAuto.Api
dotnet run --project src/AounAuto.Api --urls http://localhost:5280
```

Dans un autre terminal, envoyer un faux message signé comme Meta :

```powershell
./docs/scripts/faux-message.ps1 -Texte "Combien coûte un lavage complet ?"
```

La réponse de l'agent apparaît dans l'appli, menu **Messages** (http://localhost:5280/messages).

### Passer à Claude Haiku (production)

```powershell
dotnet user-secrets set "Anthropic:CleApi" "<clé créée sur console.anthropic.com>" -p src/AounAuto.Api
dotnet user-secrets set "Agent:Modele" "claude" -p src/AounAuto.Api
```

Ollama (llama3.1) est gratuit mais se trompe plus souvent : il lui arrive de ne pas consulter le catalogue. Les prix, durées, horaires, états de voiture et rendez-vous sont donc toujours écrits par le code à partir de la base, jamais par l'IA. L'IA choisit l'outil et peut seulement saluer ou poser une question : un filtre refuse tout chiffre, mot de prix ou engagement dans son texte. Après une correction ratée, le client reçoit « un conseiller vous répond très vite » et la conversation passe **À traiter**.

### Brancher le vrai WhatsApp (Meta)

1. Dans l'app Meta (developers.facebook.com) → WhatsApp → **Configuration de l'API** : noter l'**identifiant du numéro de téléphone** et un **jeton d'accès**.
2. Dans **Paramètres de l'app → Général** : noter la **clé secrète de l'app**.
3. Enregistrer les secrets :

```powershell
dotnet user-secrets set "WhatsApp:IdNumero" "<identifiant du numéro>" -p src/AounAuto.Api
dotnet user-secrets set "WhatsApp:Jeton" "<jeton d'accès>" -p src/AounAuto.Api
dotnet user-secrets set "WhatsApp:SecretApp" "<clé secrète de l'app>" -p src/AounAuto.Api
dotnet user-secrets set "WhatsApp:JetonVerification" "<une phrase de votre choix>" -p src/AounAuto.Api
dotnet user-secrets set "WhatsApp:Simulation" "false" -p src/AounAuto.Api
```

4. Lancer l'API et le tunnel (section 5). Le webhook doit être joignable par Meta sans connexion : créer un **second tunnel** limité au webhook n'est pas possible avec Dev Tunnels, donc pour ce test seulement, autoriser l'accès anonyme puis le retirer après :

```powershell
devtunnel access create aoun-auto --anonymous
# … test …
devtunnel access reset aoun-auto
```

   Pendant ce test, couper le mode simulation de la connexion (`Connexion:Simulation=false`) pour que personne ne puisse se connecter comme gérant par l'adresse du tunnel. Se connecter à l'appli **avant** (la session reste valable 7 jours).
5. Chez Meta → WhatsApp → **Configuration** → Webhook : URL `https://<adresse du tunnel>/api/whatsapp/webhook`, jeton de vérification = `WhatsApp:JetonVerification`, puis s'abonner au champ **messages**.
6. Depuis le téléphone client (53 106 714, ajouté aux destinataires du numéro de test), écrire au numéro de test : « Combien coûte un lavage complet ? ». L'agent répond avec le prix de la base.

La mise en ligne sur le VPS OVH (adresse fixe en HTTPS) supprime le besoin du tunnel : voir [mise-en-ligne.md](mise-en-ligne.md).

## 7. Rendez-vous

L'agent propose des créneaux libres et enregistre une **demande**. Le client n'est confirmé qu'après ta validation, dans l'appli (menu **Rendez-vous**) ou par les boutons WhatsApp. Sans réponse, tu es relancé selon le délai des réglages (60 minutes au départ), jusqu'à l'heure du créneau.

Modèles à créer chez Meta (WhatsApp Manager → Modèles de messages, langue **français**, catégorie **Utilitaire**) :

| Nom | Texte | Boutons de réponse rapide |
| --- | --- | --- |
| `alerte_rdv_gerant` | Nouvelle demande de {{1}} pour {{2}}, le {{3}}. Que décidez-vous ? | 1. Valider, 2. Refuser (dans cet ordre) |
| `rdv_confirme` | Bonjour {{1}}, votre rendez-vous du {{2}} est confirmé. Adresse : {{3}}. À bientôt ! | aucun |
| `rdv_a_rappeler` | Bonjour {{1}}, le créneau du {{2}} n'est pas possible. Le garage va vous appeler. | aucun |
| `voiture_prete` | Bonjour {{1}}, votre voiture {{2}} est prête. Montant : {{3}} DT. À bientôt ! | aucun |
| `demande_correction_caisse` | {{1}} demande une correction de la caisse du {{2}} : {{3}}. Ouvrez l'appli pour valider. | aucun |

Et pour la connexion à l'appli en production : `code_connexion`, catégorie **Authentification**, avec le bouton **Copier le code** (Meta fournit le texte). Tant que WhatsApp est simulé, le code est écrit dans le journal du serveur.

### Offres (espace client)

Deux modèles de plus, langue **français**, catégorie **Marketing** (Meta facture ces messages ; ils ne partent qu'aux clients qui ont accepté les offres) :

| Nom | Texte | Paramètres |
| --- | --- | --- |
| `offre_promo` | Bonjour {{1}}, {{2}} chez {{3}} jusqu'au {{4}}. Répondez STOP pour ne plus recevoir d'offres. | 1. prénom, 2. description de l'offre, 3. nom du garage, 4. dernier jour (jj/mm) |
| `anniversaire` | Joyeux anniversaire {{1}} ! {{2}} vous offre : {{3}}, jusqu'au {{4}}. Répondez STOP pour ne plus recevoir d'offres. | 1. prénom, 2. nom du garage, 3. nom de l'offre, 4. fin du mois (jj/mm) |

Un client qui écrit « STOP » (ou « arrêt », « stop offres ») ne reçoit plus d'offres ; l'agent lui répond quand même normalement.

La tâche Hangfire **`anniversaires`** tourne chaque jour à 7 h UTC (8 h à Tunis) : elle crée les bons d'anniversaire du mois et envoie `anniversaire` le jour même. Une promo (campagne) part depuis la page **Offres** (bouton « Envoyer sur WhatsApp », avec le nombre de destinataires et le coût estimé), une seule fois par client.

### Avis clients

Deux modèles, langue **français**, catégorie **Utilitaire** (Meta accepte une demande d'avis en Utilitaire si elle parle d'une visite précise et ne contient aucune promotion) :

| Nom | Texte | Paramètres |
| --- | --- | --- |
| `demande_avis` | Bonjour {{1}}, comment s'est passée votre visite du {{2}} chez {{3}} ? Donnez votre note ici : {{4}} Répondez STOP pour ne plus recevoir ces messages. | 1. prénom, 2. jour de la visite (jj/mm), 3. nom du garage, 4. lien personnel |
| `alerte_avis_client` | Avis de {{1}} : {{2}} sur 5, visite du {{3}}. Commentaire : {{4}}. Ouvrez l'appli pour le rappeler. | 1. client et voiture, 2. note, 3. jour de la visite, 4. commentaire |

La tâche Hangfire **`demandes-avis`** tourne chaque jour à 9 h UTC (10 h à Tunis) pour les voitures payées la veille (ou l'avant-veille si un matin a été manqué). Elle ne fait rien tant que l'admin ne l'a pas lancée dans la page **Avis clients** (`/avis`). Le lien utilise `SiteClient:Origine` (`http://localhost:3000` en développement, `https://DOMAINE_CLIENT` en production).

Le lien Google est proposé à **tous** les clients qui répondent, quelle que soit leur note : [la règle de Google](https://support.google.com/contributionpolicy/answer/7400114) interdit de solliciter seulement les avis positifs, et d'offrir quoi que ce soit contre un avis. Ne pas « corriger » ce point en masquant le lien pour les notes basses.

Les boutons ne sont acceptés que depuis le numéro `Comptes:TelephoneGerant`. En simulation, l'alerte et ses boutons s'affichent dans la console de l'API.

### Postes

Les réglages comptent à part les postes **lavage**, **detailing** et **mécanique** (1 de chaque au départ). Un rendez-vous n'occupe que le poste de son service.

Une voiture enregistrée dans **Atelier** occupe son poste jusqu'à sa fin prévue, ou jusqu'à « prête ». Si la fin prévue est dépassée, le poste est considéré comme occupé jusqu'à la fin de la journée : indiquer le temps restant pour le libérer plus tôt ou le bloquer plus longtemps. La validation d'un rendez-vous est refusée si une voiture occupe le poste à cette heure.
