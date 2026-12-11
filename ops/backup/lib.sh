#!/bin/bash
# Shared helpers of the backup scripts (spec 26). Sourced, never run. Every script sets SCRIPT before sourcing.

BACKUP_DIR="${BACKUP_DIR:-/backups}"
BACKUP_KEEP_DAILY="${BACKUP_KEEP_DAILY:-7}"
BACKUP_KEEP_WEEKLY="${BACKUP_KEEP_WEEKLY:-4}"
BACKUP_KEEP_MONTHLY="${BACKUP_KEEP_MONTHLY:-6}"
BACKUP_MIN_FREE_MB="${BACKUP_MIN_FREE_MB:-2048}"
BACKUP_OFFSITE_PATH="${BACKUP_OFFSITE_PATH:-rawaq-backups}"
LOG_DIR="$BACKUP_DIR/logs"
LOG_FILE="$LOG_DIR/backup.log"
RUNS_FILE="$LOG_DIR/runs.jsonl"
export PGCONNECT_TIMEOUT="${PGCONNECT_TIMEOUT:-10}"

# A write to a closed pipe (the psql helper died) is an error to handle, not a reason to kill the script.
trap '' PIPE

FAIL_MSG=""

init_dirs() {
    mkdir -p "$BACKUP_DIR"/daily "$BACKUP_DIR"/weekly "$BACKUP_DIR"/monthly "$LOG_DIR"
}

iso_now() { date -u +%Y-%m-%dT%H:%M:%SZ; }

log() {
    mkdir -p "$LOG_DIR"
    printf '%s [%s] %s\n' "$(date '+%Y-%m-%d %H:%M:%S')" "${SCRIPT:-lib}" "$*" | tee -a "$LOG_FILE"
}

# Records a failure reason and returns 1: `cmd || fail "why"`.
fail() { FAIL_MSG="$*"; return 1; }

free_mb() { df -Pm "$BACKUP_DIR" | awk 'NR==2 {print $4}'; }

sha_of() { sha256sum "$1" | cut -d' ' -f1; }

# Single quotes in a value are doubled; for the few values put straight in SQL text.
sql_escape() { printf '%s' "${1//\'/\'\'}"; }

# record_run KIND STARTED FINISHED OK FILE SIZE SHA MESSAGE
# One line in logs/runs.jsonl (always, it survives a dead database) and one row in ops.backup_runs (best effort: a database that is
# down or a table the API has not migrated yet only costs a warning).
record_run() {
    local kind="$1" started="$2" finished="$3" ok="$4" file="$5" size="$6" sha="$7" message="${8:0:1000}"
    mkdir -p "$LOG_DIR"
    jq -nc --arg kind "$kind" --arg startedAt "$started" --arg finishedAt "$finished" --argjson ok "$ok" \
        --arg file "$file" --arg size "$size" --arg sha "$sha" --arg message "$message" \
        '{kind: $kind, startedAt: $startedAt, finishedAt: $finishedAt, ok: $ok, file: (if $file == "" then null else $file end),
          sizeBytes: (if $size == "" then null else ($size | tonumber) end), sha256: (if $sha == "" then null else $sha end),
          message: (if $message == "" then null else $message end)}' >> "$RUNS_FILE"

    if ! psql -X -q -v ON_ERROR_STOP=1 -v kind="$kind" -v started="$started" -v finished="$finished" -v ok="$ok" \
        -v file="$file" -v size="$size" -v sha="$sha" -v msg="$message" > /dev/null 2>> "$LOG_FILE" <<'SQL'
INSERT INTO ops.backup_runs (kind, started_at, finished_at, ok, file, size_bytes, sha256, message)
VALUES (:'kind', :'started'::timestamptz, :'finished'::timestamptz, :'ok'::boolean, NULLIF(:'file', ''),
        NULLIF(:'size', '')::bigint, NULLIF(:'sha', ''), NULLIF(:'msg', ''));
SQL
    then
        log "WARNING: ops.backup_runs was not written (the database is down or the table is missing); the line is in runs.jsonl"
    fi
}

# hc_ping URL [start|fail]: Healthchecks.io (dead-man's switch). Never fails the script. /fail carries the last 10 KB of the log.
hc_ping() {
    local url="${1:-}" kind="${2:-}"
    [ -n "$url" ] || return 0
    case "$kind" in
        fail) tail -c 10240 "$LOG_FILE" 2> /dev/null | curl -fsS -m 15 --retry 2 --data-binary @- "${url%/}/fail" > /dev/null 2>&1 || true ;;
        start) curl -fsS -m 10 --retry 2 "${url%/}/start" > /dev/null 2>&1 || true ;;
        *) curl -fsS -m 10 --retry 2 "$url" > /dev/null 2>&1 || true ;;
    esac
}

# Files that belong to one backup: rawaq-YYYYMMDD-HHMM.{dump,sha256,manifest.json}.
backup_files() { printf '%s\n' "$1.dump" "$1.sha256" "$1.manifest.json"; }

# The dump files of a folder, oldest first (the timestamp is in the name).
list_dumps() { find "$1" -maxdepth 1 -type f -name 'rawaq-*.dump' 2> /dev/null | sort; }

# Verifies FILE against its .sha256 next to it (rawaq-X.dump -> rawaq-X.sha256, or rawaq-X.dump.gpg -> rawaq-X.sha256 for the plain file).
verify_sha() {
    local file="$1" dir name
    dir="$(dirname "$file")"
    name="$(basename "$file")"
    (cd "$dir" && sha256sum -c "${name%.dump}.sha256" > /dev/null 2>&1)
}
