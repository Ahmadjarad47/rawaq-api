#!/bin/bash
# Retention (spec 26 section 2.1, R5): promotes the Friday backups to weekly/ and the 1st-of-the-month ones to monthly/ (hard links on the same volume,
# so no extra room), keeps 7 days / 4 weeks / 6 months (one backup each, plus all of the newest day), never deletes the newest backup of all, drops stray .partial files and
# ops.backup_runs rows older than 180 days. Safe to run by hand at any time.
set -uo pipefail
SCRIPT=prune
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=lib.sh
. "$HERE/lib.sh"
init_dirs

# link_set FROM_DIR TO_DIR BASE: a hard link (a copy when the folders are on different filesystems) of the three files of one backup.
link_set() {
    local from="$1" to="$2" base="$3" file
    while IFS= read -r file; do
        if [ -e "$from/$file" ] && [ ! -e "$to/$file" ]; then
            ln "$from/$file" "$to/$file" 2> /dev/null || cp -p "$from/$file" "$to/$file"
        fi
    done < <(backup_files "$base")
}

promote() {
    local dump base stamp day dow
    while IFS= read -r dump; do
        base="$(basename "$dump" .dump)"
        stamp="${base#rawaq-}"
        stamp="${stamp%%-*}"
        [[ "$stamp" =~ ^[0-9]{8}$ ]] || continue
        day="${stamp:0:4}-${stamp:4:2}-${stamp:6:2}"
        dow="$(date -d "$day" +%u 2> /dev/null)" || continue
        # Friday is the weekly one (Kuwait's weekend), the 1st of the month the monthly one.
        if [ "$dow" = "5" ]; then link_set "$BACKUP_DIR/daily" "$BACKUP_DIR/weekly" "$base"; fi
        if [ "${stamp:6:2}" = "01" ]; then link_set "$BACKUP_DIR/daily" "$BACKUP_DIR/monthly" "$base"; fi
    done < <(list_dumps "$BACKUP_DIR/daily")
}

# The newest backup of all three folders (R5: it stays whatever the limits say).
newest_base() {
    local newest
    newest="$( { list_dumps "$BACKUP_DIR/daily"; list_dumps "$BACKUP_DIR/weekly"; list_dumps "$BACKUP_DIR/monthly"; } | xargs -r -n1 basename | sort | tail -n 1)"
    basename "$newest" .dump 2> /dev/null
}

# keep_days DIR N [all-of-newest-day]: the last backup of each of the newest N days that have one. Days, not files: every API release also takes a
# backup, so a count of files would let one busy day push out the whole week. With the third argument the newest day keeps all of its backups.
keep_days() {
    local dir="$1" keep="$2" all="${3:+1}" protected dump base file
    [ "$keep" -ge 1 ] 2> /dev/null || keep=1
    protected="$(newest_base)"
    while IFS= read -r dump; do
        base="$(basename "$dump" .dump)"
        if [ "$base" = "$protected" ]; then
            continue
        fi
        log "retention: removing $dir/$base"
        while IFS= read -r file; do
            unlink "$dir/$file" 2> /dev/null || true
        done < <(backup_files "$base")
    done < <(list_dumps "$dir" | sort -r | awk -F/ -v keep="$keep" -v all="${all:-0}" '
        { day = substr($NF, 7, 8); newest = (day != last); if (newest) { days++; last = day } }
        days > keep || (!newest && !(all && days == 1))')
}

promote
keep_days "$BACKUP_DIR/daily" "$BACKUP_KEEP_DAILY" all-of-newest-day
keep_days "$BACKUP_DIR/weekly" "$BACKUP_KEEP_WEEKLY"
keep_days "$BACKUP_DIR/monthly" "$BACKUP_KEEP_MONTHLY"

# Half-written files left by a killed run (a live run holds the lock and writes for far less than a day).
find "$BACKUP_DIR" -maxdepth 2 -name '*.partial' -mtime +1 -delete 2> /dev/null

# The run history: 180 days in the table, the log files trimmed to their last 5000 lines once they pass 5 MB.
psql -X -q -v ON_ERROR_STOP=1 -c "DELETE FROM ops.backup_runs WHERE started_at < now() - interval '180 days'" > /dev/null 2>> "$LOG_FILE" \
    || log "WARNING: old ops.backup_runs rows were not cleaned (database down or table missing)"
for big in "$RUNS_FILE" "$LOG_FILE"; do
    if [ -f "$big" ] && [ "$(stat -c %s "$big")" -gt 5242880 ]; then
        tail -n 5000 "$big" > "$big.tmp" && mv -f "$big.tmp" "$big"
    fi
done

log "prune done: daily $(list_dumps "$BACKUP_DIR/daily" | wc -l), weekly $(list_dumps "$BACKUP_DIR/weekly" | wc -l), monthly $(list_dumps "$BACKUP_DIR/monthly" | wc -l)"
