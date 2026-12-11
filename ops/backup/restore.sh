#!/bin/bash
# restore.sh <file> [--target <db>] [--yes-overwrite-production]   (spec 26 section 2.3, R8)
# Restores a backup into a NEW database (default rawaq_restore_YYYYMMDD) so people can pull rows out of it. Writing over the production
# database needs --yes-overwrite-production and waits 10 seconds. <file> is a path, or a bare name looked up in daily/, weekly/ and monthly/.
# A .gpg file is decrypted first with BACKUP_ENCRYPTION_PASSPHRASE. The .sha256 beside the file (rawaq-X.sha256) is checked before anything else.
# Exit codes: 0 ok, 1 failed, 2 refused (production without the flag), 3 bad input or checksum.
set -uo pipefail
SCRIPT=restore
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"

usage() { echo "usage: restore.sh <file> [--target <db>] [--yes-overwrite-production]" >&2; exit 3; }

FILE=""
TARGET=""
OVERWRITE=0
while [ $# -gt 0 ]; do
    case "$1" in
        --target) [ $# -ge 2 ] || usage; TARGET="$2"; shift 2 ;;
        --yes-overwrite-production) OVERWRITE=1; shift ;;
        -h | --help) usage ;;
        -*) echo "unknown option $1" >&2; usage ;;
        *) [ -z "$FILE" ] || usage; FILE="$1"; shift ;;
    esac
done
[ -n "$FILE" ] || usage

PRODUCTION="${PGDATABASE:-rawaq}"
TARGET="${TARGET:-rawaq_restore_$(date +%Y%m%d)}"
[[ "$TARGET" =~ ^[A-Za-z0-9_]+$ ]] || { log "refused: the target name may only have letters, digits and underscores"; exit 3; }

# R8: first of all, before reading anything.
if [ "$TARGET" = "$PRODUCTION" ] || [ "$TARGET" = "rawaq" ]; then
    if [ "$OVERWRITE" -ne 1 ]; then
        log "REFUSED: $TARGET is the production database. Use --yes-overwrite-production if you really mean it (stop api and web first)."
        exit 2
    fi
    log "WARNING: overwriting the PRODUCTION database '$TARGET' in 10 seconds. Ctrl+C to stop."
    sleep 10
fi

if [ ! -f "$FILE" ]; then
    for dir in daily weekly monthly; do
        if [ -f "$BACKUP_DIR/$dir/$FILE" ]; then FILE="$BACKUP_DIR/$dir/$FILE"; break; fi
    done
fi
[ -f "$FILE" ] || { log "no such file: $FILE"; exit 3; }

WORK=""
cleanup() {
    if [ -n "$WORK" ] && [ -d "$WORK" ]; then
        rm -r -- "$WORK"
    fi
}
trap cleanup EXIT

# Checksum first: of the file itself (a plain .dump) or of the decrypted dump (a .gpg, whose .sha256 is the plain file's).
SIDECAR="$(dirname "$FILE")/$(basename "${FILE%.gpg}" .dump).sha256"
[ -f "$SIDECAR" ] || { log "no checksum file beside the backup ($(basename "$SIDECAR")); refusing to restore an unchecked file"; exit 3; }

DUMP="$FILE"
if [[ "$FILE" == *.gpg ]]; then
    [ -n "${BACKUP_ENCRYPTION_PASSPHRASE:-}" ] || { log "$FILE is encrypted: set BACKUP_ENCRYPTION_PASSPHRASE"; exit 3; }
    WORK="$(mktemp -d)"
    DUMP="$WORK/$(basename "${FILE%.gpg}")"
    if ! printf '%s' "$BACKUP_ENCRYPTION_PASSPHRASE" | gpg --batch --yes --quiet --pinentry-mode loopback --passphrase-fd 0 -o "$DUMP" --decrypt "$FILE" 2>> "$LOG_FILE"; then
        log "could not decrypt $FILE (wrong passphrase?)"
        exit 3
    fi
fi

# The sidecar names rawaq-X.dump; check the dump we hold under that name.
if ! (cd "$(dirname "$DUMP")" && sed "s|  .*|  $(basename "$DUMP")|" "$SIDECAR" | sha256sum -c - > /dev/null 2>&1); then
    log "CHECKSUM MISMATCH: $FILE is damaged or was changed; nothing was restored"
    exit 3
fi
log "checksum ok: $(basename "$DUMP")"

if [ "$TARGET" != "$PRODUCTION" ] && [ "$TARGET" != "rawaq" ]; then
    if psql -X -qAt -d postgres -c "SELECT 1 FROM pg_database WHERE datname = '$TARGET'" | grep -q 1; then
        log "the database $TARGET already exists; pick another with --target (nothing was changed)"
        exit 3
    fi
    createdb "$TARGET" || { log "could not create the database $TARGET"; exit 1; }
    log "created database $TARGET"
fi

log "restoring into $TARGET ..."
if ! pg_restore --clean --if-exists --no-owner --exit-on-error -j 4 -d "$TARGET" "$DUMP" 2>> "$LOG_FILE"; then
    log "pg_restore FAILED into $TARGET (see $LOG_FILE)"
    exit 1
fi
log "restore ok: $(basename "$DUMP") -> $TARGET"
