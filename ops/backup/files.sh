#!/bin/bash
# The copy of the files bucket (spec 28 section 2.4): rawaq-files holds the part 15 attachments (customer photos, documents, signatures) and the
# product photos and models. Run by backup.sh after the dump, or by hand. `rclone sync` from the MinIO remote of the RCLONE_CONFIG_MINIO_*
# variables (the read-only rawaq-backup user) to:
#   - $BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/files/ when the off-site copy is on, through an rclone crypt layer keyed with
#     BACKUP_ENCRYPTION_PASSPHRASE (customer files never leave unencrypted, spec 26 R6; the upload is refused without the passphrase):
#     the mirror in its folder `mirror`, what a run removed or replaced in `deleted/<date>`;
#   - /backups/files/ (the backups volume) when it is off, what a run removed or replaced in /backups/files-deleted/<date>.
# The copy follows the bucket, but never blindly:
#   - an empty (or missing) bucket while the copy holds files is refused and the copy is not touched: that is a lost or recreated
#     bucket (the miniodata volume gone, a restore half done), not a customer who deleted everything;
#   - a file the bucket no longer has is moved to the dated `deleted` folder, never deleted, and one run moves at most 10% of the copy
#     (at least 100 files); more than that fails the run;
#   - the dated folders are dropped after KEEP_DELETED_DAYS, like the bucket drops its old versions after 30 days.
# Off while RCLONE_CONFIG_MINIO_ACCESS_KEY_ID is empty. A failure is recorded like the other runs: kind offsite with a remote, backup without.
set -uo pipefail
SCRIPT=files
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"
init_dirs

BUCKET=rawaq-files
KEEP_DELETED_DAYS=30
if [ -z "${RCLONE_CONFIG_MINIO_ACCESS_KEY_ID:-}" ]; then
    log "files copy is off (RCLONE_CONFIG_MINIO_ACCESS_KEY_ID is empty)"
    exit 0
fi

STARTED="$(iso_now)"
STAMP="$(date +%Y-%m-%d-%H%M)"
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
    TARGET="filescrypt:mirror"
    DELETED="filescrypt:deleted"
    SHOWN="$RCLONE_CONFIG_FILESCRYPT_REMOTE/ (encrypted)"
else
    TARGET="$BACKUP_DIR/files"
    DELETED="$BACKUP_DIR/files-deleted"
    SHOWN="$TARGET/"
fi

# count_files REMOTE: how many files it holds; 0 when the bucket or folder does not exist (rclone exit 3). Any other error fails.
count_files() {
    local out rc
    out="$(rclone size --json "$1" 2>> "$LOG_FILE")"
    rc=$?
    if [ "$rc" -eq 3 ]; then
        echo 0
        return 0
    fi
    [ "$rc" -eq 0 ] && jq -er '.count' <<< "$out"
}

in_bucket="$(count_files "minio:$BUCKET")" || fail_run "could not list the bucket"
in_copy="$(count_files "$TARGET")" || fail_run "could not list the copy at $SHOWN"
if [ "$in_bucket" -eq 0 ] && [ "$in_copy" -gt 0 ]; then
    fail_run "refused: the bucket lists no file while the copy holds $in_copy (a lost or recreated bucket?); the copy was not touched"
fi
max_moves=$((in_copy / 10))
[ "$max_moves" -ge 100 ] || max_moves=100

if ! err="$(rclone sync "minio:$BUCKET" "$TARGET" --backup-dir "$DELETED/$STAMP" --max-delete "$max_moves" 2>&1)"; then
    if printf '%s' "$err" | grep -q 'max-delete'; then
        fail_run "stopped: the bucket lost more files since the last copy than one run may move ($max_moves); those were moved to $DELETED/$STAMP, nothing was deleted. Check the bucket, then run files.sh again to move the rest"
    fi
    # rclone removes nothing from the copy after a read error; the reason is on its ERROR / "Failed to sync" lines.
    why="$(printf '%s\n' "$err" | grep -E 'ERROR|Failed' | tail -n 2)"
    [ -n "$why" ] || why="$(printf '%s\n' "$err" | tail -n 2)"
    fail_run "rclone sync failed: $(printf '%s' "$why" | tr '\n' ' ' | cut -c1-800)"
fi

# The dated folders of what earlier runs moved away, once older than KEEP_DELETED_DAYS (their names sort by date).
cutoff="$(date -d "-$KEEP_DELETED_DAYS days" +%Y-%m-%d)"
while IFS= read -r folder; do
    folder="${folder%/}"
    [[ "$folder" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}-[0-9]{4}$ ]] || continue
    if [[ "$folder" < "$cutoff" ]]; then
        rclone purge "$DELETED/$folder" 2>> "$LOG_FILE" || log "WARNING: could not drop $DELETED/$folder"
    fi
done < <(rclone lsf --dirs-only "$DELETED" 2> /dev/null)

size="$(rclone size --json "$TARGET" 2> /dev/null | jq -r '"\(.count) files, \(.bytes) bytes"' 2> /dev/null)"
log "files copy ok: bucket $BUCKET -> $SHOWN${size:+ ($size)}"
