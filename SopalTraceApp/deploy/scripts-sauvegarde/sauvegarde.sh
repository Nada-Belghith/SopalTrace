#!/bin/bash
# Sauvegardes automatiques de SopalTrace dans Docker (service « sauvegarde » de docker-compose.prod.yml).
#
#   sans argument          : tourne en continu (complète chaque nuit, journal toutes les 15 minutes, test chaque dimanche)
#   complete | journal     : une sauvegarde tout de suite, par exemple avant une mise à jour :
#                            docker compose -f docker-compose.prod.yml exec sauvegarde bash /scripts/sauvegarde.sh complete
#   test                   : test de restauration tout de suite
#
# Même logique que sauvegarde.ps1 (Windows) : les deux appellent sauvegarder.sql et restaurer.sql.
# Chaque passage est écrit dans journal-sauvegardes.txt, à côté des sauvegardes (SOPALTRACE_BACKUP_DIR sur le serveur).
set -uo pipefail

BASE="${SOPAL_BASE:-SopalTraceDB}"
HEURE_COMPLETE="${HEURE_COMPLETE:-01:00}"
MINUTES_JOURNAL="${MINUTES_JOURNAL:-15}"
JOURS_CONSERVATION="${JOURS_CONSERVATION:-14}"
ICI=/sauvegardes                  # dossier vu par ce conteneur
CHEZ_SQL=/var/opt/mssql/backup    # le même dossier, vu par le conteneur SQL Server (c'est lui qui écrit les fichiers)
JOURNAL="$ICI/journal-sauvegardes.txt"
SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -C -S "${SQL_SERVEUR:-sqlserver}" -U sa -P "$MSSQL_SA_PASSWORD" -b -I -f 65001 -W)

ecrire() { echo "$(date '+%Y-%m-%d %H:%M:%S') [$1] $2" | tee -a "$JOURNAL"; }

# Lignes de progression de SQL Server retirées : le journal garde les messages des scripts et les erreurs.
resume() { grep -v -E '^(Processed [0-9]+ pages|(BACKUP|RESTORE) .*successfully processed|[0-9]+ percent processed|The backup set on file [0-9]+ is valid)' | tr -s '\n' '|' | sed 's/|$//; s/|/ | /g'; }

lancer() {  # $1 = complete | journal | test
    local sortie code
    if [ "$1" = test ]; then
        sortie=$(SOPAL_BASE="$BASE" SOPAL_CIBLE="${BASE}_TestRestauration" SOPAL_JUSQUA=MAINTENANT SOPAL_SUPPRIMER=1 \
                 "${SQLCMD[@]}" -i /scripts/restaurer.sql 2>&1); code=$?
    else
        sortie=$(SOPAL_BASE="$BASE" SOPAL_DOSSIER="$CHEZ_SQL" SOPAL_TYPE="${1^^}" "${SQLCMD[@]}" -i /scripts/sauvegarder.sql 2>&1); code=$?
    fi
    if [ $code -ne 0 ]; then
        ecrire "$1" "ÉCHEC $(echo "$sortie" | resume)"
        return 1
    fi
    ecrire "$1" "OK $(echo "$sortie" | resume)"
    # Nettoyage seulement après une sauvegarde réussie : il reste toujours une sauvegarde récente.
    if [ "$1" != test ]; then
        find "$ICI" -maxdepth 1 -type f \( -name '*.bak' -o -name '*.trn' \) -mtime +"$JOURS_CONSERVATION" -print -delete |
            while read -r f; do ecrire "$1" "Supprimé (plus de $JOURS_CONSERVATION jours) : $(basename "$f")"; done
    fi
}

# SQL Server tourne sous l'utilisateur mssql (10001) : il doit pouvoir écrire dans le dossier monté depuis le serveur.
chown 10001:0 "$ICI" && chmod 770 "$ICI"

if [ $# -gt 0 ]; then lancer "$1"; exit $?; fi

# Attente de la base (premier démarrage : créée par init-db), puis mode FULL pour pouvoir revenir à la minute près.
until [ "$("${SQLCMD[@]}" -h -1 -Q "SET NOCOUNT ON; SELECT DB_ID(N'$BASE')" 2>/dev/null | tr -dc '0-9')" != "" ]; do sleep 30; done
"${SQLCMD[@]}" -Q "IF (SELECT recovery_model_desc FROM sys.databases WHERE name = N'$BASE') <> 'FULL' ALTER DATABASE [$BASE] SET RECOVERY FULL;" \
    || ecrire demarrage "ÉCHEC passage en mode FULL"

derniere_complete() {  # âge en secondes de la dernière sauvegarde complète (très grand s'il n'y en a pas)
    local f; f=$(ls -t "$ICI"/*_COMPLETE_*.bak 2>/dev/null | head -n 1)
    if [ -n "$f" ]; then echo $(( $(date +%s) - $(stat -c %Y "$f") )); else echo 999999999; fi
}

while true; do
    age=$(derniere_complete)
    faite_aujourdhui=$([ "$age" -lt $(( $(date +%s) - $(date -d 'today 00:00' +%s) )) ] && echo 1 || echo 0)
    # Complète : chaque nuit après HEURE_COMPLETE, ou tout de suite s'il n'y en a pas depuis plus de 25 heures.
    if { [ "$faite_aujourdhui" = 0 ] && [ "$(date +%H:%M)" \> "$HEURE_COMPLETE" -o "$(date +%H:%M)" = "$HEURE_COMPLETE" ]; } \
        || [ "$age" -gt 90000 ]; then
        lancer complete
    else
        lancer journal
    fi
    # Test de restauration : le dimanche, une fois, après 03:00 ; et dès la première sauvegarde (installation).
    marque="$ICI/.test-$(date +%Y%m%d)"
    if { [ "$(date +%u)" = 7 ] && [ "$(date +%H)" -ge 3 ] && [ ! -f "$marque" ]; } || ! ls "$ICI"/.test-* > /dev/null 2>&1; then
        lancer test && touch "$marque"
        find "$ICI" -maxdepth 1 -name '.test-*' -mtime +30 -delete
    fi
    sleep $(( MINUTES_JOURNAL * 60 - $(date +%s) % (MINUTES_JOURNAL * 60) ))
done
