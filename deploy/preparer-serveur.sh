#!/usr/bin/env bash
# Prépare un VPS OVH neuf sous Ubuntu 24.04, une seule fois.
# À lancer avec sudo par l'utilisateur créé par OVH (« ubuntu »), après s'être connecté avec la clé SSH :
#   sudo bash preparer-serveur.sh
# Ce que fait le script :
#   - mises à jour de sécurité automatiques ;
#   - Docker depuis le dépôt officiel de Docker ;
#   - pare-feu : seuls SSH, HTTP et HTTPS sont ouverts ;
#   - connexion SSH par clé uniquement (mot de passe refusé) ;
#   - utilisateur « aoun » pour l'appli et le déploiement, dossier /srv/aoun-auto ;
#   - sauvegarde de la base chaque nuit à 3 h (heure de Tunis).
set -euo pipefail
[ "$(id -u)" -eq 0 ] || { echo "Lancer avec sudo."; exit 1; }
UTILISATEUR_OVH="${SUDO_USER:-ubuntu}"

echo "== Mises à jour"
apt-get update
DEBIAN_FRONTEND=noninteractive apt-get -y upgrade
DEBIAN_FRONTEND=noninteractive apt-get -y install ca-certificates curl ufw unattended-upgrades
dpkg-reconfigure -f noninteractive unattended-upgrades
timedatectl set-timezone Africa/Tunis

echo "== Docker (dépôt officiel)"
install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
chmod a+r /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  > /etc/apt/sources.list.d/docker.list
apt-get update
apt-get -y install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

echo "== Utilisateur aoun"
id aoun >/dev/null 2>&1 || adduser --disabled-password --gecos "" aoun
usermod -aG docker aoun
install -d -m 700 -o aoun -g aoun /home/aoun/.ssh
# Même clé SSH que l'utilisateur OVH ; la clé du déploiement GitHub s'ajoute ensuite (docs/mise-en-ligne.md).
cat "/home/$UTILISATEUR_OVH/.ssh/authorized_keys" >> /home/aoun/.ssh/authorized_keys
sort -u -o /home/aoun/.ssh/authorized_keys /home/aoun/.ssh/authorized_keys
chown aoun:aoun /home/aoun/.ssh/authorized_keys
chmod 600 /home/aoun/.ssh/authorized_keys
install -d -m 750 -o aoun -g aoun /srv/aoun-auto /srv/aoun-auto/sauvegardes

echo "== SSH par clé uniquement"
cat > /etc/ssh/sshd_config.d/99-aoun-auto.conf <<'CONF'
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
CONF
systemctl reload ssh

echo "== Pare-feu"
ufw default deny incoming
ufw default allow outgoing
ufw allow OpenSSH
ufw allow 80/tcp
ufw allow 443/tcp
ufw allow 443/udp
ufw --force enable

echo "== Sauvegarde chaque nuit à 3 h"
echo "0 3 * * * aoun /srv/aoun-auto/sauvegarde.sh >> /srv/aoun-auto/sauvegardes/journal.log 2>&1" > /etc/cron.d/aoun-auto-sauvegarde

echo
echo "Serveur prêt. Suite : docs/mise-en-ligne.md, étape « Premier démarrage »."
