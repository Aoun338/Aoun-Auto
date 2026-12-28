#!/usr/bin/env bash
# Remet la base dans l'état d'une sauvegarde. ÉCRASE les données actuelles.
#   ./restaurer.sh /srv/aoun-auto/sauvegardes/aounauto-AAAA-MM-JJ-HHMM.dump
set -euo pipefail

DOSSIER="${DOSSIER:-/srv/aoun-auto}"
fichier="${1:?Indiquer le fichier .dump à restaurer}"
compose=(docker compose -f "$DOSSIER/docker-compose.prod.yml" --project-directory "$DOSSIER")

read -r -p "Remplacer TOUTES les données actuelles par $fichier ? Taper oui : " reponse
[ "$reponse" = "oui" ] || { echo "Annulé."; exit 1; }

sql() { "${compose[@]}" exec -T postgres psql -U aoun -d postgres -v ON_ERROR_STOP=1 -q -c "$1" < /dev/null; }

# La sauvegarde est d'abord remise dans une base neuve : une table ajoutée depuis ne peut plus gêner,
# et les données actuelles ne sont remplacées que si tout a réussi. L'appli redémarre dans tous les cas.
trap '"${compose[@]}" start api < /dev/null' EXIT
"${compose[@]}" stop api < /dev/null
sql 'DROP DATABASE IF EXISTS aounauto_restauration WITH (FORCE)'
sql 'CREATE DATABASE aounauto_restauration'
if ! "${compose[@]}" exec -T postgres pg_restore -U aoun -d aounauto_restauration --exit-on-error --no-owner < "$fichier"; then
  sql 'DROP DATABASE IF EXISTS aounauto_restauration WITH (FORCE)'
  echo "Restauration impossible : les données actuelles n'ont pas changé." >&2
  exit 1
fi
# Les deux noms changent ensemble (une seule transaction) ; l'ancienne base n'est supprimée qu'après.
sql 'DROP DATABASE IF EXISTS aounauto_avant WITH (FORCE)'
sql 'ALTER DATABASE aounauto RENAME TO aounauto_avant; ALTER DATABASE aounauto_restauration RENAME TO aounauto'
sql 'DROP DATABASE aounauto_avant WITH (FORCE)'
"${compose[@]}" start api < /dev/null
trap - EXIT
echo "Base restaurée depuis $fichier."

# Photos des inspections et factures d'achat : les archives mensuelles de sauvegardes/photos remettent les fichiers manquants.
archives=("$DOSSIER"/sauvegardes/photos/photos-*.tar.gz)
if [ -e "${archives[0]}" ]; then
  read -r -p "Remettre aussi les photos et les factures (${#archives[@]} archives) ? Taper oui : " reponse
  if [ "$reponse" = "oui" ]; then
    for archive in "${archives[@]}"; do
      "${compose[@]}" exec -T api tar -C /home/app/photos -xzf - < "$archive"
    done
    echo "Photos et factures remises."
  fi
fi
