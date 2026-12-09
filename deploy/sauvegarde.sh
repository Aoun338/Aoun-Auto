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

# Photos des inspections : une archive par mois, gardées toutes (une photo d'un mois passé ne change plus).
# Refaites chaque nuit pour le mois en cours et le précédent (photos ajoutées ou retirées le jour du changement de mois).
PHOTOS="$CIBLE/photos"
mkdir -p "$PHOTOS"
compose=(docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER")
for mois in "$(date +%Y-%m)" "$(date -d "$(date +%Y-%m-01) -1 month" +%Y-%m)"; do
  if "${compose[@]}" exec -T api test -d "/home/app/photos/$mois"; then
    archive="$PHOTOS/photos-$mois.tar.gz"
    "${compose[@]}" exec -T api tar -C /home/app/photos -czf - "$mois" > "$archive.partiel"
    mv "$archive.partiel" "$archive"
    chmod 600 "$archive"
    echo "Photos sauvegardées : $archive ($(du -h "$archive" | cut -f1))"
  fi
done
