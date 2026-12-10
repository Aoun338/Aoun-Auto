#!/usr/bin/env bash
# Remet la base dans l'état d'une sauvegarde. ÉCRASE les données actuelles.
#   ./restaurer.sh /srv/aoun-auto/sauvegardes/aounauto-AAAA-MM-JJ-HHMM.dump
set -euo pipefail

DOSSIER="${DOSSIER:-/srv/aoun-auto}"
fichier="${1:?Indiquer le fichier .dump à restaurer}"
compose=(docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER")

read -r -p "Remplacer TOUTES les données actuelles par $fichier ? Taper oui : " reponse
[ "$reponse" = "oui" ] || { echo "Annulé."; exit 1; }

"${compose[@]}" stop api
"${compose[@]}" exec -T postgres pg_restore -U aoun -d aounauto --clean --if-exists --no-owner < "$fichier"
"${compose[@]}" start api
echo "Base restaurée depuis $fichier."

# Photos des inspections : les archives mensuelles de sauvegardes/photos remettent les fichiers manquants.
archives=("$DOSSIER"/sauvegardes/photos/photos-*.tar.gz)
if [ -e "${archives[0]}" ]; then
  read -r -p "Remettre aussi les photos des inspections (${#archives[@]} archives) ? Taper oui : " reponse
  if [ "$reponse" = "oui" ]; then
    for archive in "${archives[@]}"; do
      "${compose[@]}" exec -T api tar -C /home/app/photos -xzf - < "$archive"
    done
    echo "Photos remises."
  fi
fi
