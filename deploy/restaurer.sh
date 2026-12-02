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
