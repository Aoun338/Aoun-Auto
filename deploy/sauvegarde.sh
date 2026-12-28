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
# « < /dev/null » partout : sinon docker compose exec lit l'entrée du script de déploiement, qui s'arrête alors sans erreur.
# Format « custom » de pg_dump : compressé, restaurable avec pg_restore.
docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER" \
  exec -T postgres pg_dump -U aoun -d aounauto -Fc < /dev/null > "$fichier.partiel"
mv "$fichier.partiel" "$fichier"
chmod 600 "$fichier"

# Supprime les plus anciennes au-delà de $GARDER.
ls -1t "$CIBLE"/aounauto-*.dump | tail -n +"$((GARDER + 1))" | xargs -r rm -f
echo "Sauvegarde faite : $fichier ($(du -h "$fichier" | cut -f1))"

# Fichiers (volume « photos ») : une archive par mois, gardées toutes (un fichier d'un mois passé ne change plus).
# Elle contient tous les dossiers du mois : photos des inspections (AAAA-MM), factures d'achat (factures/AAAA-MM)
# et tout dossier nommé « quelque-chose-AAAA-MM ».
# Refaite chaque nuit pour le mois en cours et le précédent (fichiers ajoutés ou retirés le jour du changement de mois).
PHOTOS="$CIBLE/photos"
mkdir -p "$PHOTOS"
compose=(docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER")
for mois in "$(date +%Y-%m)" "$(date -d "$(date +%Y-%m-01) -1 month" +%Y-%m)"; do
  dossiers=$("${compose[@]}" exec -T api sh -c \
    'cd /home/app/photos && for d in "$1" *-"$1" */"$1"; do if [ -d "$d" ]; then echo "$d"; fi; done' sh "$mois" < /dev/null)
  if [ -n "$dossiers" ]; then
    mapfile -t liste <<< "$dossiers"
    archive="$PHOTOS/photos-$mois.tar.gz"
    "${compose[@]}" exec -T api tar -C /home/app/photos -czf - -- "${liste[@]}" < /dev/null > "$archive.partiel"
    mv "$archive.partiel" "$archive"
    chmod 600 "$archive"
    echo "Fichiers sauvegardés : $archive ($(du -h "$archive" | cut -f1)) : ${liste[*]}"
  fi
done
