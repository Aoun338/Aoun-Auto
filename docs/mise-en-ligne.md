# Mettre Aoun Auto en ligne (VPS OVH)

Guide pas à pas, à suivre une seule fois. Ensuite, chaque mise à jour part toute seule de GitHub.

Sur le serveur tournent quatre conteneurs Docker :

- **api** : l'appli (API + PWA du gérant) ;
- **client** : le site des clients en Next.js (réservation, suivi de la voiture, fidélité) ;
- **postgres** : la base, jamais ouverte sur Internet ;
- **caddy** : le HTTPS (certificats Let's Encrypt gratuits, renouvelés seuls) et l'aiguillage entre les deux domaines.

Fichiers utiles : `Dockerfile`, `front-client/Dockerfile`, `deploy/docker-compose.prod.yml`, `deploy/Caddyfile`, `deploy/.env.exemple`, `deploy/preparer-serveur.sh`, `deploy/sauvegarde.sh`, `deploy/restaurer.sh`, `.github/workflows/deploiement.yml`, `docs/scripts/recuperer-sauvegardes.ps1`.

> **Sécurité.** Ne jamais mettre dans Git, ni envoyer par message : le fichier `.env`, les clés SSH privées, les jetons Meta ou la clé Anthropic. Tant que `WHATSAPP_SIMULATION=true`, aucun message WhatsApp ne part.

## 1. Créer une clé SSH sur le PC (une fois)

Dans PowerShell :

```powershell
ssh-keygen -t ed25519 -C "pc-oussama"
```

Accepter l'emplacement proposé et choisir une phrase de passe. La clé publique à donner à OVH est le contenu de :

```powershell
Get-Content $env:USERPROFILE\.ssh\id_ed25519.pub
```

## 2. Commander le VPS chez OVH

Sur https://www.ovhcloud.com/fr/vps/configurator/ :

- **VPS-1** (2 vCores, 4 Go, 40 Go) ;
- période : **Aucun engagement** (le prix affiché « à partir de » suppose 12 mois, renouvelés automatiquement) ;
- localisation : **Europe (France - Gravelines)** ;
- image : **Ubuntu 24.04** ;
- options payantes : aucune n'est nécessaire (sauvegarde quotidienne incluse ; la copie hors du serveur se fait à l'étape 8).

Vérifier le total TTC avant de payer. Si OVH le propose, coller la clé publique SSH de l'étape 1. OVH envoie ensuite par e-mail l'**adresse IP** du VPS et le nom d'utilisateur (`ubuntu`).

## 3. Les noms de domaine

Il faut deux noms, sur le même domaine acheté une seule fois :

| Variable | Exemple | Ce qu'on y trouve |
| --- | --- | --- |
| `DOMAINE` | `app.aoun-auto.tn` | l'appli du gérant et de l'atelier, le webhook de Meta, `/sante` |
| `DOMAINE_CLIENT` | `aoun-auto.tn` | le site des clients (réservation, suivi, fidélité) |

Sur `DOMAINE_CLIENT`, Caddy envoie les adresses `/api/...` directement à l'API et le reste au site Next.js : pour le navigateur du client, tout vient de la même adresse.

1. Acheter un domaine (chez OVH ou ailleurs) ou utiliser des sous-domaines que vous possédez déjà.
2. Dans sa zone DNS, créer deux enregistrements **A**, tous les deux vers l'adresse IP du VPS : nom `app`, et nom vide (le domaine lui-même) pour le site client.
3. Vérifier depuis le PC (la réponse doit être l'IP du VPS ; cela peut prendre jusqu'à quelques heures) :

```powershell
Resolve-DnsName app.aoun-auto.tn
Resolve-DnsName aoun-auto.tn
```

Les deux noms doivent pointer vers le VPS **avant** le premier déploiement, sinon Caddy ne peut pas obtenir les certificats.

## 4. Préparer le serveur (une fois)

Depuis le dossier du dépôt, sur le PC :

```powershell
scp deploy/preparer-serveur.sh ubuntu@IP_DU_VPS:
ssh ubuntu@IP_DU_VPS
```

À la première connexion, SSH affiche l'empreinte du serveur : la comparer avec celle de l'espace client OVH si elle y figure, puis répondre `yes`. Ensuite, sur le serveur :

```bash
sudo bash preparer-serveur.sh
```

Le script installe les mises à jour automatiques et Docker, ouvre seulement SSH, HTTP et HTTPS, interdit la connexion par mot de passe, crée l'utilisateur **aoun** et le dossier `/srv/aoun-auto`, et programme la sauvegarde de 3 h.

Vérifier qu'on peut se connecter en `aoun` **avant** de fermer la session `ubuntu` :

```powershell
ssh aoun@IP_DU_VPS
```

## 5. Le fichier de configuration `.env` (une fois)

Depuis le PC :

```powershell
scp deploy/.env.exemple aoun@IP_DU_VPS:/srv/aoun-auto/.env
ssh aoun@IP_DU_VPS
```

Sur le serveur :

```bash
cd /srv/aoun-auto
chmod 600 .env
openssl rand -hex 24   # à copier dans POSTGRES_PASSWORD
openssl rand -hex 32   # à copier dans JWT_CLE
nano .env              # remplir DOMAINE, DOMAINE_CLIENT, POSTGRES_PASSWORD, JWT_CLE ; enregistrer avec Ctrl+O, quitter avec Ctrl+X
```

Garder `WHATSAPP_SIMULATION=true` pour le premier démarrage. `POSTGRES_PASSWORD` ne doit plus changer ensuite : la base est créée avec ce mot de passe.

## 6. Autoriser GitHub à déployer (une fois)

1. Sur le PC, créer une clé réservée au déploiement (**sans** phrase de passe, car GitHub l'utilise seul) :

```powershell
ssh-keygen -t ed25519 -f $env:USERPROFILE\.ssh\aoun-deploiement -N '""' -C "github-deploiement"
```

2. L'ajouter au serveur :

```powershell
Get-Content $env:USERPROFILE\.ssh\aoun-deploiement.pub | ssh aoun@IP_DU_VPS "cat >> ~/.ssh/authorized_keys"
```

3. Relever l'empreinte du serveur, déjà vérifiée à l'étape 4 :

```powershell
ssh-keyscan -t ed25519 IP_DU_VPS
```

4. Sur GitHub, dépôt **Aoun-Auto** → **Settings** → **Environments** → **New environment** : `production`. On peut y cocher **Required reviewers** pour valider chaque déploiement d'un clic.
5. **Settings** → **Secrets and variables** → **Actions** :
   - secrets : `SSH_HOTE` = IP du VPS ; `SSH_UTILISATEUR` = `aoun` ; `SSH_CLE` = tout le contenu de `aoun-deploiement` (le fichier **sans** `.pub`) ; `SSH_HOTE_CONNU` = la ligne affichée à l'étape 3 ;
   - variables (onglet **Variables**) : `DOMAINE` et `DOMAINE_CLIENT` = les deux noms de l'étape 3 du guide.

## 7. Premier déploiement

GitHub ne propose le bouton **Run workflow** que si le fichier `.github/workflows/deploiement.yml` est sur `main`. Il faut donc d'abord fusionner les branches des étapes dans `main`, par une pull request (jamais de commit direct sur `main`). Dès que cette fusion arrive sur `main`, le déploiement part tout seul (si les secrets et les variables ci-dessus manquent, le workflow fait les tests et les images puis s’arrête proprement, sans toucher de serveur) ; ensuite, chaque push sur `main` redéploie. On peut aussi relancer à la main : GitHub → **Actions** → **Déploiement** → **Run workflow**.

Le workflow lance les tests (.NET et site client), construit les deux images (`aoun-auto` et `aoun-auto-client`), les range dans les paquets GitHub (privés), sauvegarde la base, met à jour le serveur, puis vérifie `https://DOMAINE/sante` et `https://DOMAINE_CLIENT`. Au premier démarrage, l'appli crée les tables et le compte du gérant.

**Se connecter** : ouvrir `https://DOMAINE`, saisir le numéro du gérant. Tant que WhatsApp est simulé, le code n'est envoyé nulle part : il est écrit dans le journal du serveur, que seul l'administrateur peut lire :

```bash
cd /srv/aoun-auto && docker compose -f docker-compose.prod.yml logs api | grep "code de connexion" | tail -1
```

Sur l'iPhone : Safari → `https://DOMAINE` → Partager → **Sur l'écran d'accueil**. Plus besoin de tunnel.

**Site client** : ouvrir `https://DOMAINE_CLIENT` sur un téléphone, se connecter avec un numéro client (même code dans le journal tant que WhatsApp est simulé) et faire une réservation : elle arrive dans les rendez-vous du gérant.

## 8. Sauvegardes

- **Sur le serveur** : chaque nuit à 3 h (heure de Tunis), et avant chaque déploiement, dans `/srv/aoun-auto/sauvegardes` (14 gardées). Lancer à la main : `/srv/aoun-auto/sauvegarde.sh`.
- **Photos des inspections et factures d'achat** : elles ne sont pas dans la base mais dans le volume Docker `photos`. La même sauvegarde en fait une archive par mois dans `/srv/aoun-auto/sauvegardes/photos` (toutes gardées) ; le script du PC les copie aussi, dans `sauvegardes\photos`. Compter environ 1 à 2 Go par mois pour 20 voitures inspectées par jour.
- **Hors du serveur (obligatoire)** : si le VPS est perdu, ses sauvegardes le sont aussi. Le PC les copie avec `docs/scripts/recuperer-sauvegardes.ps1`, par défaut dans OneDrive (donc aussi dans le cloud de Microsoft) :

```powershell
powershell -File docs/scripts/recuperer-sauvegardes.ps1 -Serveur aoun@IP_DU_VPS
```

Pour le faire chaque jour, créer une tâche dans le **Planificateur de tâches** Windows (déclencheur : tous les jours à 9 h ; action : `powershell.exe` avec les arguments `-File "C:\Users\Espace_info\source\repos\aoun-auto\docs\scripts\recuperer-sauvegardes.ps1" -Serveur aoun@IP_DU_VPS`). La clé SSH de l'étape 1 doit alors être chargée dans l'agent SSH de Windows (`ssh-add`), sinon la phrase de passe bloque la tâche.

- **Restaurer** (écrase les données actuelles, demande de taper `oui`). La sauvegarde est d'abord remise dans une base neuve ; si elle est abîmée, les données actuelles ne changent pas :

```bash
/srv/aoun-auto/restaurer.sh /srv/aoun-auto/sauvegardes/aounauto-AAAA-MM-JJ-HHMM.dump
```

Pour restaurer une copie du PC, l'envoyer d'abord : `scp fichier.dump aoun@IP_DU_VPS:/srv/aoun-auto/sauvegardes/`.

## 9. Revenir à la version précédente

Les versions déployées sont listées dans `/srv/aoun-auto/deploiements.log` (une ligne par déploiement : image de l'appli, puis image du site client). Sur le serveur :

```bash
cd /srv/aoun-auto
AOUN_IMAGE=ghcr.io/aoun338/aoun-auto:<sha> AOUN_IMAGE_CLIENT=ghcr.io/aoun338/aoun-auto-client:<sha> docker compose -f docker-compose.prod.yml up -d
```

Le serveur doit alors être connecté aux paquets GitHub (`docker login ghcr.io` avec un jeton GitHub qui a le droit `read:packages`). Si la version récente a modifié la base, restaurer aussi la sauvegarde faite juste avant le déploiement.

## 10. Passer en vrai (plus tard, avec la validation d'Oussama)

1. Clé Anthropic dans `ANTHROPIC_CLE_API` (`AGENT_MODELE=claude`).
2. WhatsApp chez Meta : renseigner `WHATSAPP_ID_NUMERO`, `WHATSAPP_JETON`, `WHATSAPP_SECRET_APP`, `WHATSAPP_JETON_VERIFICATION` ; webhook `https://DOMAINE/api/whatsapp/webhook`, champ **messages** ; faire valider les modèles de `docs/developpement.md` section 7, dont `code_connexion` (catégorie **Authentification**, bouton « Copier le code »).
3. Mettre `WHATSAPP_SIMULATION=false`, puis appliquer :

```bash
cd /srv/aoun-auto && docker compose -f docker-compose.prod.yml up -d
```

## 11. Carte fidélité dans Google Wallet (gratuit, facultatif)

Sans ces réglages, l'appli marche normalement : le bouton « Ajouter à Google Wallet » n'apparaît simplement pas.

1. Sur https://pay.google.com/business/console, avec le compte Google du garage : créer le compte émetteur (nom public « Aoun Auto »), accepter les conditions. Noter l'**identifiant émetteur** (Issuer ID).
2. Sur https://console.cloud.google.com : créer un projet, activer **Google Wallet API**, créer un **compte de service**, puis une **clé JSON** (téléchargée sur le PC).
3. Dans la Wallet Console, onglet **Utilisateurs** : inviter l'adresse e-mail du compte de service avec le rôle **Développeur**.
4. Copier la clé sur le serveur et renseigner `.env` :

```powershell
ssh aoun@IP_DU_VPS "mkdir -p /srv/aoun-auto/secrets && chmod 700 /srv/aoun-auto/secrets"
scp C:\chemin\vers\cle.json aoun@IP_DU_VPS:/srv/aoun-auto/secrets/google-wallet.json
```

```bash
cd /srv/aoun-auto && chmod 644 secrets/google-wallet.json && nano .env   # GOOGLE_WALLET_ID_EMETTEUR=338800000…
docker compose -f docker-compose.prod.yml up -d
```

5. Tant que Google n'a pas validé le compte (mode démo), seuls les comptes Google ajoutés comme testeurs peuvent enregistrer la carte. Pour l'ouvrir à tous les clients : Wallet Console → **Demander l'accès de publication** (Google relit la carte, quelques jours).

Apple Wallet (iPhone) demande un compte Apple Developer payant (99 $ par an) : pas branché pour l'instant.

## Commandes utiles sur le serveur

```bash
cd /srv/aoun-auto
docker compose -f docker-compose.prod.yml ps            # état des conteneurs
docker compose -f docker-compose.prod.yml logs -f api   # journal de l'appli (Ctrl+C pour sortir)
docker compose -f docker-compose.prod.yml logs -f client   # journal du site client
docker compose -f docker-compose.prod.yml restart api   # redémarrer l'appli
df -h /                                                  # place restante sur le disque
```
