#!/bin/bash
# The nightly backup (spec 26 section 2.1, rules R1-R4): pg_dump -Fc into daily/, a .sha256 and a .manifest.json beside it,
# then prune.sh, offsite.sh and files.sh (the files bucket, spec 28). A failure leaves nothing half written and is recorded in ops.backup_runs and logs/runs.jsonl.
set -uo pipefail
SCRIPT=backup
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"

init_dirs
STARTED="$(iso_now)"

# R3: one backup at a time.
exec 9> "$BACKUP_DIR/.lock"
if ! flock -n 9; then
    log "another backup is already running"
    record_run backup "$STARTED" "$(iso_now)" false "" "" "" "already running"
    exit 1
fi

hc_ping "${BACKUP_HEALTHCHECK_URL:-}" start
BASE=""
DIR="$BACKUP_DIR/daily"

cleanup_partial() {
    [ -n "$BASE" ] && rm -f "$DIR/$BASE.dump.partial" "$DIR/$BASE.sha256.partial" "$DIR/$BASE.manifest.json.partial"
}

# Writes the dump, its checksum and its manifest. Sets FAIL_MSG and returns 1 on any problem.
do_backup() {
    local free stamp snapshot version last_migration counts finished size sha err
    free="$(free_mb)" || fail "could not read the free space of $BACKUP_DIR" || return 1
    # R4: not enough room, do not even start (and never delete extra backups to make room).
    if [ "$free" -lt "$BACKUP_MIN_FREE_MB" ]; then
        fail "free space ${free} MB is below BACKUP_MIN_FREE_MB=${BACKUP_MIN_FREE_MB}" || return 1
    fi

    stamp="$(date +%Y%m%d-%H%M)"
    BASE="rawaq-$stamp"

    # One REPEATABLE READ snapshot shared by pg_dump and the counts, so the manifest matches the dump to the row.
    coproc PSQL { psql -X -qAt -v ON_ERROR_STOP=1 2>> "$LOG_FILE"; }
    local psql_pid="$PSQL_PID"
    # shellcheck disable=SC2064
    q() { echo "$1" >&"${PSQL[1]}" && read -r -t 120 REPLY_LINE <&"${PSQL[0]}"; }
    echo "BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;" >&"${PSQL[1]}" || fail "could not open a database session (PostgreSQL is down?)" || return 1
    q "SELECT pg_export_snapshot();" || fail "could not open a database session (PostgreSQL is down?)" || return 1
    snapshot="$REPLY_LINE"

    err="$(pg_dump -Fc -Z 6 --snapshot="$snapshot" -f "$DIR/$BASE.dump.partial" 2>&1)" || { fail "pg_dump failed: $err" || return 1; }
    # R1: the file must be readable as an archive.
    err="$(pg_restore --list "$DIR/$BASE.dump.partial" 2>&1 > /dev/null)" || { fail "pg_restore --list could not read the dump: $err" || return 1; }

    q "SHOW server_version;" || fail "could not read the server version" || return 1
    version="${REPLY_LINE%% *}"
    q "SELECT coalesce((SELECT migration_id FROM public.__ef_migrations_history ORDER BY migration_id DESC LIMIT 1), '');" \
        || fail "could not read the last migration" || return 1
    last_migration="$REPLY_LINE"
    q "SELECT json_build_object('sales.orders', (SELECT count(*) FROM sales.orders), 'crm.customers', (SELECT count(*) FROM crm.customers),
        'sales.quotes', (SELECT count(*) FROM sales.quotes), 'inventory.stock_items', (SELECT count(*) FROM inventory.stock_items),
        'identity.users', (SELECT count(*) FROM identity.users))::text;" || fail "could not count the rows for the manifest" || return 1
    counts="$REPLY_LINE"
    echo "COMMIT;" >&"${PSQL[1]}" 2> /dev/null || true
    kill "$psql_pid" 2> /dev/null || true

    finished="$(iso_now)"
    size="$(stat -c %s "$DIR/$BASE.dump.partial")"
    sha="$(sha_of "$DIR/$BASE.dump.partial")" || fail "could not compute the checksum" || return 1
    printf '%s  %s\n' "$sha" "$BASE.dump" > "$DIR/$BASE.sha256.partial" || fail "could not write the checksum file" || return 1
    jq -n --arg file "$BASE.dump" --arg sha "$sha" --argjson size "$size" --arg startedAt "$STARTED" --arg finishedAt "$finished" \
        --arg pgVersion "$version" --arg lastMigration "$last_migration" --argjson counts "$counts" \
        '{file: $file, sha256: $sha, sizeBytes: $size, startedAt: $startedAt, finishedAt: $finishedAt, pgVersion: $pgVersion,
          lastMigration: $lastMigration, counts: $counts}' > "$DIR/$BASE.manifest.json.partial" || fail "could not write the manifest" || return 1

    # R2: the dump is renamed last, so a .dump in daily/ always has its checksum and manifest.
    mv -f "$DIR/$BASE.sha256.partial" "$DIR/$BASE.sha256" && mv -f "$DIR/$BASE.manifest.json.partial" "$DIR/$BASE.manifest.json" \
        && mv -f "$DIR/$BASE.dump.partial" "$DIR/$BASE.dump" || fail "could not move the finished files into place" || return 1
    RESULT_FILE="$BASE.dump"
    RESULT_SIZE="$size"
    RESULT_SHA="$sha"
    return 0
}

if do_backup; then
    record_run backup "$STARTED" "$(iso_now)" true "$RESULT_FILE" "$RESULT_SIZE" "$RESULT_SHA" ""
    log "backup ok: $RESULT_FILE ($RESULT_SIZE bytes, sha256 $RESULT_SHA)"
    "$HERE/prune.sh" || log "WARNING: prune.sh failed"
    offsite_ok=0
    if [ -n "${BACKUP_OFFSITE_REMOTE:-}" ]; then
        "$HERE/offsite.sh" || offsite_ok=1
    fi
    # Spec 28: the files bucket, after the off-site dumps (so a failed copy is the latest offsite row, not hidden behind a good one).
    files_ok=0
    "$HERE/files.sh" || files_ok=1
    if [ "$offsite_ok" -eq 0 ] && [ "$files_ok" -eq 0 ]; then
        hc_ping "${BACKUP_HEALTHCHECK_URL:-}"
    fi
    exit 0
fi

cleanup_partial
log "backup FAILED: $FAIL_MSG"
record_run backup "$STARTED" "$(iso_now)" false "" "" "" "$FAIL_MSG"
hc_ping "${BACKUP_HEALTHCHECK_URL:-}" fail
exit 1
