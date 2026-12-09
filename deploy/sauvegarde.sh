#!/usr/bin/env bash
# Sauvegarde quotidienne de la base, lancée par cron sur le VPS (voir docs/mise-en-ligne.md).
# Garde les 14 dernières sauvegardes dans /srv/aoun-auto/sauvegardes.
# La copie HORS du serveur est faite par le PC (docs/scripts/recuperer-sauvegardes.ps1).
set -euo pipefail

DOSSIER="${DOSSIER:-/srv/aoun-auto}"
CIBLE="$DOSSIER/sauvegardes"
GARDER="${GARDER:-14}"
mkdir -p "$CIBLE"

fichier="$CIBLE/aounauto-$(date +%Y-%m-%d-%H%M).dump"
# Format « custom » de pg_dump : compressé, restaurable avec pg_restore.
docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER" \
  exec -T postgres pg_dump -U aoun -d aounauto -Fc > "$fichier.partiel"
mv "$fichier.partiel" "$fichier"
chmod 600 "$fichier"

# Supprime les plus anciennes au-delà de $GARDER.
ls -1t "$CIBLE"/aounauto-*.dump | tail -n +"$((GARDER + 1))" | xargs -r rm -f
echo "Sauvegarde faite : $fichier ($(du -h "$fichier" | cut -f1))"
