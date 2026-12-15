#!/bin/bash
# The copy of the files bucket (spec 28 section 2.4): rawaq-files holds the part 15 attachments (customer photos, documents, signatures) and the
# product photos and models. Run by backup.sh after the dump, or by hand. `rclone sync` from the MinIO remote of the RCLONE_CONFIG_MINIO_*
# variables (the read-only rawaq-backup user) to:
#   - $BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/files/ when the off-site copy is on, through an rclone crypt layer keyed with
#     BACKUP_ENCRYPTION_PASSPHRASE: customer files never leave unencrypted (spec 26 R6), and the upload is refused without the passphrase;
#   - /backups/files/ (the backups volume) when it is off.
# The target mirrors the bucket: a file deleted from the bucket goes from the copy too (the bucket itself keeps old versions for 30 days).
# Off while RCLONE_CONFIG_MINIO_ACCESS_KEY_ID is empty. A failure is recorded like the other runs: kind offsite with a remote, backup without.
set -uo pipefail
SCRIPT=files
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"
init_dirs

BUCKET=rawaq-files
if [ -z "${RCLONE_CONFIG_MINIO_ACCESS_KEY_ID:-}" ]; then
    log "files copy is off (RCLONE_CONFIG_MINIO_ACCESS_KEY_ID is empty)"
    exit 0
fi

STARTED="$(iso_now)"
KIND=backup
[ -n "${BACKUP_OFFSITE_REMOTE:-}" ] && KIND=offsite

fail_run() {
    log "files copy FAILED: $1"
    record_run "$KIND" "$STARTED" "$(iso_now)" false "" "" "" "files copy of the bucket $BUCKET: $1"
    hc_ping "${BACKUP_HEALTHCHECK_URL:-}" fail
    exit 1
}

if [ "$KIND" = offsite ]; then
    if [ -z "${BACKUP_ENCRYPTION_PASSPHRASE:-}" ]; then
        fail_run "refused: BACKUP_ENCRYPTION_PASSPHRASE is empty, nothing was uploaded"
    fi
    # The crypt remote lives in the environment of this run only; rclone wants its password obscured (read from stdin, never on a command line).
    export RCLONE_CONFIG_FILESCRYPT_TYPE=crypt
    export RCLONE_CONFIG_FILESCRYPT_REMOTE="${BACKUP_OFFSITE_REMOTE}:${BACKUP_OFFSITE_PATH%/}/files"
    RCLONE_CONFIG_FILESCRYPT_PASSWORD="$(printf '%s' "$BACKUP_ENCRYPTION_PASSPHRASE" | rclone obscure - 2>> "$LOG_FILE")" \
        || fail_run "rclone could not take the passphrase"
    export RCLONE_CONFIG_FILESCRYPT_PASSWORD
    TARGET="filescrypt:"
    SHOWN="$RCLONE_CONFIG_FILESCRYPT_REMOTE/ (encrypted)"
else
    TARGET="$BACKUP_DIR/files"
    SHOWN="$TARGET/"
fi

if ! err="$(rclone sync "minio:$BUCKET" "$TARGET" 2>&1)"; then
    # rclone deletes nothing on the target after a read error; the reason is on its ERROR / "Failed to sync" lines.
    why="$(printf '%s\n' "$err" | grep -E 'ERROR|Failed' | tail -n 2)"
    [ -n "$why" ] || why="$(printf '%s\n' "$err" | tail -n 2)"
    fail_run "rclone sync failed: $(printf '%s' "$why" | tr '\n' ' ' | cut -c1-800)"
fi
size="$(rclone size --json "$TARGET" 2> /dev/null | jq -r '"\(.count) files, \(.bytes) bytes"' 2> /dev/null)"
log "files copy ok: bucket $BUCKET -> $SHOWN${size:+ ($size)}"
