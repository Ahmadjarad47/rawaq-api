#!/bin/bash
# The weekly restore test (spec 26 section 2.3, R10): restores the newest daily backup into a throwaway PostgreSQL started inside this container
# (127.0.0.1:5433, its own data folder under /tmp), then checks the migration and every row count against the manifest and runs a join on the big
# tables. Never touches the production server. The result goes to ops.backup_runs (kind restore_test), logs/runs.jsonl and Healthchecks.io.
set -uo pipefail
SCRIPT=restore-test
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"
init_dirs

STARTED="$(iso_now)"
DB=rawaq_restore_test
PORT=5433
TMP=""
SERVER_USER=postgres
FILE_NAME=""
FILE_SIZE=""
FILE_SHA=""

exec 8> "$BACKUP_DIR/.lock-restore-test"
if ! flock -n 8; then
    log "another restore test is already running"
    record_run restore_test "$STARTED" "$(iso_now)" false "" "" "" "already running"
    exit 1
fi

hc_ping "${RESTORE_TEST_HEALTHCHECK_URL:-}" start

# Always stop the temporary server and delete its folder.
cleanup() {
    if [ -n "$TMP" ] && [ -d "$TMP" ]; then
        gosu "$SERVER_USER" pg_ctl -D "$TMP/data" -m immediate stop > /dev/null 2>&1 || true
        rm -r -- "$TMP"
    fi
    TMP=""
}
trap cleanup EXIT

# Tables come from the manifest, so only names of the form schema.table are put in SQL.
valid_table() { [[ "$1" =~ ^[a-z_]+\.[a-z_]+$ ]]; }

run_test() {
    local dump base manifest err expected last table want got
    dump="$(list_dumps "$BACKUP_DIR/daily" | tail -n 1)"
    [ -n "$dump" ] || fail "there is no daily backup to test" || return 1
    base="$(basename "$dump" .dump)"
    FILE_NAME="$base.dump"
    FILE_SIZE="$(stat -c %s "$dump")"
    manifest="$BACKUP_DIR/daily/$base.manifest.json"

    # 1. checksum, before anything is restored.
    verify_sha "$dump" || fail "CHECKSUM MISMATCH for $FILE_NAME: the file is damaged, nothing was restored" || return 1
    FILE_SHA="$(sha_of "$dump")"
    [ -f "$manifest" ] || fail "the manifest of $FILE_NAME is missing" || return 1

    # 2. a throwaway server: own data folder, trust auth, 127.0.0.1 only, no fsync (it is disposable).
    TMP="$(mktemp -d /tmp/restore-test.XXXXXX)"
    chown "$SERVER_USER" "$TMP"
    err="$(gosu "$SERVER_USER" initdb -D "$TMP/data" -U postgres --auth=trust -E UTF8 2>&1)" || { fail "initdb failed: $err" || return 1; }
    err="$(gosu "$SERVER_USER" pg_ctl -D "$TMP/data" -w -t 60 -l "$TMP/server.log" \
        -o "-p $PORT -c listen_addresses=127.0.0.1 -c unix_socket_directories=$TMP -c fsync=off -c full_page_writes=off -c synchronous_commit=off" start 2>&1)" \
        || { fail "the temporary PostgreSQL did not start: $err $(tail -n 5 "$TMP/server.log" 2> /dev/null)" || return 1; }

    local t=(env -u PGPASSWORD PGHOST=127.0.0.1 PGPORT=$PORT PGUSER=postgres PGDATABASE=postgres)
    "${t[@]}" createdb "$DB" || fail "could not create the test database" || return 1

    # 3. full restore.
    err="$("${t[@]}" pg_restore --no-owner --no-privileges --exit-on-error -j 4 -d "$DB" "$dump" 2>&1)" || { fail "pg_restore failed: ${err:0:600}" || return 1; }

    # 4a. last migration.
    expected="$(jq -r '.lastMigration' "$manifest")"
    last="$("${t[@]}" psql -X -qAt -d "$DB" -c "SELECT coalesce((SELECT migration_id FROM public.__ef_migrations_history ORDER BY migration_id DESC LIMIT 1), '')" 2>&1)" \
        || { fail "could not read the migration history: $last" || return 1; }
    [ "$last" = "$expected" ] || fail "last migration is '$last', the manifest says '$expected'" || return 1

    # 4b. every count exactly as in the manifest.
    while IFS=$'\t' read -r table want; do
        valid_table "$table" || { fail "the manifest has a strange table name: $table" || return 1; }
        got="$("${t[@]}" psql -X -qAt -d "$DB" -c "SELECT count(*) FROM $table" 2>&1)" || { fail "could not count $table: $got" || return 1; }
        [ "$got" = "$want" ] || { fail "$table has $got rows, the manifest says $want" || return 1; }
    done < <(jq -r '.counts | to_entries[] | [.key, (.value | tostring)] | @tsv' "$manifest")

    # 4c. a join over the big tables must run without an error.
    err="$("${t[@]}" psql -X -qAt -d "$DB" -c "SELECT count(*) FROM sales.orders o JOIN sales.order_items i ON i.order_id = o.id" 2>&1)" \
        || { fail "the orders/order_items query failed: ${err:0:400}" || return 1; }
    return 0
}

if run_test; then
    cleanup
    record_run restore_test "$STARTED" "$(iso_now)" true "$FILE_NAME" "$FILE_SIZE" "$FILE_SHA" ""
    log "restore test ok: $FILE_NAME restored, migration and all counts match the manifest"
    hc_ping "${RESTORE_TEST_HEALTHCHECK_URL:-}"
    exit 0
fi

cleanup
log "restore test FAILED: $FAIL_MSG"
record_run restore_test "$STARTED" "$(iso_now)" false "$FILE_NAME" "$FILE_SIZE" "$FILE_SHA" "$FAIL_MSG"
hc_ping "${RESTORE_TEST_HEALTHCHECK_URL:-}" fail
exit 1
