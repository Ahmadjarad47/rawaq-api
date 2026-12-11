#!/bin/bash
# Container start: builds the crontab from the schedules and runs crond in the foreground.
set -euo pipefail

BACKUP_SCHEDULE="${BACKUP_SCHEDULE:-0 3 * * *}"
RESTORE_TEST_SCHEDULE="${RESTORE_TEST_SCHEDULE:-30 4 * * 6}"

mkdir -p "${BACKUP_DIR:-/backups}"/{daily,weekly,monthly,logs}
# '|' is the sed delimiter: the schedules never contain it.
sed -e "s|@BACKUP_SCHEDULE@|${BACKUP_SCHEDULE}|" -e "s|@RESTORE_TEST_SCHEDULE@|${RESTORE_TEST_SCHEDULE}|" \
    /etc/backup-crontab.template > /etc/crontabs/root
echo "backup: crond starting (TZ=${TZ:-}). backup '${BACKUP_SCHEDULE}', restore test '${RESTORE_TEST_SCHEDULE}'"
if [ -z "${BACKUP_OFFSITE_REMOTE:-}" ]; then
    echo "backup: off-site copy is OFF (BACKUP_OFFSITE_REMOTE is empty)"
fi

exec crond -f -l 8 -L /dev/stdout
