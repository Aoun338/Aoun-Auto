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
