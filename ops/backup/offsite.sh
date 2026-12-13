#!/bin/bash
# The off-site copy (spec 26 section 2.2, R6, R7). Does nothing unless BACKUP_OFFSITE_REMOTE is set. Every dump is encrypted with gpg (AES256,
# symmetric) BEFORE it leaves the server; with no BACKUP_ENCRYPTION_PASSPHRASE the upload is refused. rclone takes its remote from the
# RCLONE_CONFIG_<NAME>_* environment variables, there is no config file. A failure never touches the local backups (R7): the next run
# uploads whatever is missing (rclone copy skips what is already there).
set -uo pipefail
SCRIPT=offsite
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"
init_dirs

if [ -z "${BACKUP_OFFSITE_REMOTE:-}" ]; then
    log "off-site copy is off (BACKUP_OFFSITE_REMOTE is empty)"
    exit 0
fi

STARTED="$(iso_now)"
STAGE="$BACKUP_DIR/.offsite"
REMOTE="${BACKUP_OFFSITE_REMOTE}:${BACKUP_OFFSITE_PATH%/}"
LAST_FILE=""
LAST_SIZE=""
LAST_SHA=""

fail_run() {
    log "off-site FAILED: $1"
    record_run offsite "$STARTED" "$(iso_now)" false "$LAST_FILE" "$LAST_SIZE" "$LAST_SHA" "$1"
    hc_ping "${BACKUP_HEALTHCHECK_URL:-}" fail
    exit 1
}

# R6: customer data and phone numbers never leave unencrypted.
if [ -z "${BACKUP_ENCRYPTION_PASSPHRASE:-}" ]; then
    fail_run "refused: BACKUP_ENCRYPTION_PASSPHRASE is empty, nothing was uploaded"
fi

# stage_folder NAME: encrypts the dumps of daily|weekly|monthly that are not staged yet (gpg salts every run, so a staged file is kept:
# rclone then sees the same file again and skips it) and copies the checksum files, which are plain.
stage_folder() {
    local name="$1" dump base out staged
    mkdir -p "$STAGE/$name"
    while IFS= read -r dump; do
        base="$(basename "$dump" .dump)"
        out="$STAGE/$name/$base.dump.gpg"
        if [ ! -e "$out" ]; then
            if ! printf '%s' "$BACKUP_ENCRYPTION_PASSPHRASE" | gpg --batch --yes --quiet --pinentry-mode loopback --passphrase-fd 0 \
                --symmetric --cipher-algo AES256 -o "$out.partial" "$dump" 2>> "$LOG_FILE"; then
                unlink "$out.partial" 2> /dev/null || true
                fail_run "gpg could not encrypt $base.dump"
            fi
            mv -f "$out.partial" "$out"
        fi
        cp -p "$BACKUP_DIR/$name/$base.sha256" "$STAGE/$name/$base.sha256" 2> /dev/null || true
        LAST_FILE="$base.dump.gpg"
        LAST_SIZE="$(stat -c %s "$out")"
        LAST_SHA="$(cut -d' ' -f1 "$BACKUP_DIR/$name/$base.sha256" 2> /dev/null)"
    done < <(list_dumps "$BACKUP_DIR/$name")
    # Staged files whose backup is gone locally are dropped (the remote keeps its own retention below).
    while IFS= read -r staged; do
        if [ ! -e "$BACKUP_DIR/$name/$(basename "$staged" .gpg)" ]; then
            unlink "$staged" 2> /dev/null || true
            unlink "${staged%.dump.gpg}.sha256" 2> /dev/null || true
        fi
    done < <(find "$STAGE/$name" -type f -name 'rawaq-*.dump.gpg' 2> /dev/null)
}

for folder in daily weekly monthly; do
    stage_folder "$folder"
done

for folder in daily weekly monthly; do
    if ! err="$(rclone copy "$STAGE/$folder" "$REMOTE/$folder/" 2>&1)"; then
        fail_run "rclone copy of $folder failed: $err"
    fi
done

# remote_prune URL MIN_AGE NAME: deletes remote files older than MIN_AGE. A folder that does not exist yet (rclone exit 3) is fine.
remote_prune() {
    local url="$1" age="$2" name="$3" rc
    rclone delete "$url" --min-age "$age" > /dev/null 2>> "$LOG_FILE"
    rc=$?
    if [ "$rc" -ne 0 ] && [ "$rc" -ne 3 ]; then
        log "WARNING: remote retention ($name) failed"
    fi
}

# The same retention on the other side, by age: a day more than the local limit. It only runs when the newest local backup is younger than
# the daily limit, so a stopped backup never makes the remote delete its last good copy (R5).
newest_age_days=999
newest="$(list_dumps "$BACKUP_DIR/daily" | tail -n 1)"
if [ -n "$newest" ]; then
    newest_age_days=$(( ($(date +%s) - $(stat -c %Y "$newest")) / 86400 ))
fi
if [ "$newest_age_days" -le "$BACKUP_KEEP_DAILY" ]; then
    remote_prune "$REMOTE/daily/" "$((BACKUP_KEEP_DAILY + 1))d" "daily"
    remote_prune "$REMOTE/weekly/" "$((BACKUP_KEEP_WEEKLY * 7 + 1))d" "weekly"
    remote_prune "$REMOTE/monthly/" "$((BACKUP_KEEP_MONTHLY * 31 + 1))d" "monthly"
else
    log "remote retention skipped: the newest local backup is $newest_age_days days old"
fi

record_run offsite "$STARTED" "$(iso_now)" true "$LAST_FILE" "$LAST_SIZE" "$LAST_SHA" ""
log "off-site ok: copied to $REMOTE (latest $LAST_FILE)"
