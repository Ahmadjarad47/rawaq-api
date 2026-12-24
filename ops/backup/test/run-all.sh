#!/bin/bash
# Scenarios S26.1 to S26.9 of spec 26 section 5, run against the real backup image and a throwaway PostgreSQL on a private Docker network.
# Nothing is published on the host (no ports, so no clash with 55432 / 6379 or another project) and everything lives under the compose-style
# project name `rawaq-ops-test`; it is all removed at the end. Needs Docker, nothing else.
#   ./ops/backup/test/run-all.sh            (from the repository root, or anywhere)
# S26.10 to S26.14 are ordinary integration tests (tests/Rawaq.IntegrationTests/Ops).
set -uo pipefail
export MSYS_NO_PATHCONV=1   # Git Bash on Windows must not rewrite /backups into a Windows path

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT=rawaq-ops-test
NET=$PROJECT
PG=$PROJECT-pg
HC=$PROJECT-hc
VOL=$PROJECT-backups
IMAGE=rawaq-backup:test
PGPASS=ops_test_pw
PASSPHRASE='correct horse battery staple'

PASS=0
FAIL=0
ok() { PASS=$((PASS + 1)); echo "  ok   $*"; }
bad() { FAIL=$((FAIL + 1)); echo "  FAIL $*"; }
check() { if eval "$2"; then ok "$1"; else bad "$1  [$2]"; fi; }

cleanup() {
    docker rm -f "$PG" "$HC" > /dev/null 2>&1
    docker volume rm "$VOL" > /dev/null 2>&1
    docker network rm "$NET" > /dev/null 2>&1
}
trap cleanup EXIT
cleanup

# b ENV... -- CMD...   : one script in a throwaway container on the test network and the shared backups volume.
b() {
    local envs=()
    while [ "$1" != "--" ]; do envs+=(-e "$1"); shift; done
    shift
    docker run --rm --network "$NET" -v "$VOL":/backups -e PGHOST=$PG -e PGUSER=rawaq -e PGPASSWORD=$PGPASS -e PGDATABASE=rawaq \
        -e BACKUP_MIN_FREE_MB=50 "${envs[@]}" --entrypoint bash "$IMAGE" -c "$@"
}
sql() { docker exec "$PG" psql -U rawaq -d "${2:-rawaq}" -qAt -c "$1"; }

echo "== building the backup image and starting a throwaway PostgreSQL (no host ports)"
(cd "$HERE/.." && docker build -q -t "$IMAGE" . > /dev/null) || { echo "image build failed"; exit 1; }
docker network create "$NET" > /dev/null
docker volume create "$VOL" > /dev/null
docker run -d --name "$PG" --network "$NET" --network-alias postgres -e POSTGRES_DB=rawaq -e POSTGRES_USER=rawaq -e POSTGRES_PASSWORD=$PGPASS postgres:17-alpine > /dev/null
until docker exec "$PG" pg_isready -U rawaq -d rawaq > /dev/null 2>&1; do sleep 1; done
sleep 2
docker exec -i "$PG" psql -U rawaq -d rawaq -v ON_ERROR_STOP=1 -q < "$HERE/fixtures.sql" || { echo "fixtures failed"; exit 1; }

echo "== S26.0 container: crontab from the schedules, Kuwait time, crond running"
CID="$(docker run -d --network "$NET" -e PGHOST=$PG -e PGUSER=rawaq -e PGPASSWORD=$PGPASS -e BACKUP_SCHEDULE='5 4 * * *' -e RESTORE_TEST_SCHEDULE='6 5 * * 0' "$IMAGE")"
sleep 3
check "crontab has both schedules" "docker exec $CID cat /etc/crontabs/root | grep -q '^5 4 \\* \\* \\* /usr/local/bin/cron-run.sh backup.sh' && docker exec $CID cat /etc/crontabs/root | grep -q '^6 5 \\* \\* 0 /usr/local/bin/cron-run.sh restore-test.sh'"
check "crond is running" "docker exec $CID pidof crond > /dev/null"
check "timezone is Asia/Kuwait (+03)" "[ \"\$(docker exec $CID date +%z)\" = '+0300' ]"
check "cron-run.sh hands PID 1's environment to the script" "docker exec $CID /usr/local/bin/cron-run.sh lib.sh 2>&1 | grep -qv 'No such'; docker exec $CID bash -c 'tr \"\\0\" \"\\n\" < /proc/1/environ | grep -q ^PGHOST='"
docker rm -f "$CID" > /dev/null

echo "== S26.1 backup.sh: dump + sha256 + manifest, readable, ok row in ops.backup_runs"
OUT="$(b -- 'backup.sh' 2>&1)"; RC=$?
echo "$OUT" | sed 's/^/    /'
check "exit 0" "[ $RC -eq 0 ]"
DUMP="$(b -- 'ls /backups/daily/*.dump | head -n1 | xargs basename')"
check "a .dump exists" "[ -n '$DUMP' ]"
BASE="${DUMP%.dump}"
check "the .sha256 and .manifest.json exist" "b -- 'test -f /backups/daily/$BASE.sha256 && test -f /backups/daily/$BASE.manifest.json'"
check "pg_restore --list reads the dump" "b -- 'pg_restore --list /backups/daily/$DUMP > /dev/null'"
check "sha256 verifies" "b -- 'cd /backups/daily && sha256sum -c $BASE.sha256 > /dev/null'"
check "no .partial left" "[ \"\$(b -- 'ls /backups/daily | grep -c partial')\" = '0' ]"
check "manifest counts and migration are right" "b -- 'jq -e \".counts[\\\"sales.orders\\\"]==40 and .counts[\\\"identity.users\\\"]==5 and .counts[\\\"inventory.stock_items\\\"]==14 and .lastMigration==\\\"20261211084821_Ops\\\" and .pgVersion!=\\\"\\\"\" /backups/daily/$BASE.manifest.json > /dev/null'"
check "ops.backup_runs has backup ok=true" "[ \"\$(sql \"SELECT count(*) FROM ops.backup_runs WHERE kind='backup' AND ok\")\" = '1' ]"

echo "== S26.2 postgres down: no dump, no .partial, ok=false in runs.jsonl"
docker stop "$PG" > /dev/null
OUT="$(b BACKUP_DIR=/work2 -- 'backup.sh 2>&1; echo "rc=$?"; echo "dumps=$(ls /work2/daily 2>/dev/null | grep -c -E "dump|partial")"; tail -n1 /work2/logs/runs.jsonl')"
echo "$OUT" | sed 's/^/    /'
check "backup.sh failed" "echo '$OUT' | grep -q 'rc=1'"
check "nothing left in daily/" "echo '$OUT' | grep -q 'dumps=0'"
check "runs.jsonl has ok=false" "echo '$OUT' | grep -q '\"ok\":false'"
docker start "$PG" > /dev/null
until docker exec "$PG" pg_isready -U rawaq -d rawaq > /dev/null 2>&1; do sleep 1; done

echo "== S26.3 two backups at once: one wins, one says already running"
OUT="$(b BACKUP_DIR=/work3 -- 'backup.sh > /tmp/a.log 2>&1 & backup.sh > /tmp/b.log 2>&1 & wait; cat /tmp/a.log /tmp/b.log')"
check "exactly one backup ok" "[ \"\$(echo '$OUT' | grep -c 'backup ok')\" = '1' ]"
check "the other says already running" "echo '$OUT' | grep -q 'already running'"

echo "== S26.4 ten fake daily backups (two Fridays and a 1st), then prune.sh"
OUT="$(b BACKUP_DIR=/work4 -- 'mkdir -p /work4/daily /work4/weekly /work4/monthly /work4/logs
for d in 20261127 20261128 20261129 20261130 20261201 20261202 20261203 20261204 20261205 20261206; do
  for ext in dump sha256 manifest.json; do echo x > /work4/daily/rawaq-$d-0300.$ext; done
done
prune.sh > /dev/null 2>&1
echo "daily=$(ls /work4/daily/*.dump | wc -l) weekly=$(ls /work4/weekly/*.dump | wc -l) monthly=$(ls /work4/monthly/*.dump | wc -l)"
echo "weekly: $(ls /work4/weekly/*.dump | xargs -n1 basename | tr "\n" " ")"
echo "monthly: $(ls /work4/monthly/*.dump | xargs -n1 basename | tr "\n" " ")"
echo "newest: $(ls /work4/daily/*.dump | tail -n1 | xargs basename)"')"
echo "$OUT" | sed 's/^/    /'
check "7 daily, 2 weekly (the Fridays), 1 monthly (the 1st)" "echo '$OUT' | grep -q 'daily=7 weekly=2 monthly=1'"
check "the weekly ones are the two Fridays" "echo '$OUT' | grep -q 'weekly: rawaq-20261127-0300.dump rawaq-20261204-0300.dump'"
check "the monthly one is the 1st" "echo '$OUT' | grep -q 'monthly: rawaq-20261201-0300.dump'"
check "the newest backup is kept" "echo '$OUT' | grep -q 'newest: rawaq-20261206-0300.dump'"
OUT="$(b BACKUP_DIR=/work4b BACKUP_KEEP_DAILY=0 BACKUP_KEEP_WEEKLY=0 BACKUP_KEEP_MONTHLY=0 -- 'mkdir -p /work4b/daily /work4b/weekly /work4b/monthly /work4b/logs
for d in 20261203 20261204; do for ext in dump sha256 manifest.json; do echo x > /work4b/daily/rawaq-$d-0300.$ext; done; done
prune.sh > /dev/null 2>&1; ls /work4b/daily/*.dump | xargs -n1 basename | tr "\n" " "')"
check "R5: limits of 0 still keep the newest backup" "echo '$OUT' | grep -q 'rawaq-20261204-0300.dump'"

OUT="$(b BACKUP_DIR=/work4c -- 'mkdir -p /work4c/daily /work4c/weekly /work4c/monthly /work4c/logs
for d in 20261217-0300 20261218-0300 20261218-1500 20261219-0300 20261220-0300 20261221-0300 20261222-0300 20261223-0300 20261223-1100 20261224-0300 20261224-1136 20261224-1139 20261224-1311 20261224-1325 20261224-1437 20261224-1738 20261224-1804; do
  for ext in dump sha256 manifest.json; do echo x > /work4c/daily/rawaq-$d.$ext; done
done
prune.sh > /dev/null 2>&1
echo "old: $(ls /work4c/daily/*.dump | xargs -n1 basename | grep -v 20261224 | tr "\n" " ")"
echo "today=$(ls /work4c/daily/rawaq-20261224-*.dump | wc -l) sidecars=$(ls /work4c/daily/*.sha256 /work4c/daily/*.json | wc -l) weekly=$(ls /work4c/weekly/*.dump | xargs -n1 basename | tr "\n" " ")"')"
echo "$OUT" | sed 's/^/    /'
check "a day with many releases does not push out the week: the last backup of each earlier day stays" "echo '$OUT' | grep -q 'old: rawaq-20261218-1500.dump rawaq-20261219-0300.dump rawaq-20261220-0300.dump rawaq-20261221-0300.dump rawaq-20261222-0300.dump rawaq-20261223-1100.dump $'"
check "the newest day keeps all of its backups, the week has one" "echo '$OUT' | grep -q 'today=8 sidecars=28 weekly=rawaq-20261218-1500.dump $'"

echo "== S26.5 restore-test.sh: ok, migration and counts match, restore_test ok=true"
OUT="$(b -- 'restore-test.sh' 2>&1)"; RC=$?
echo "$OUT" | sed 's/^/    /'
check "exit 0" "[ $RC -eq 0 ]"
check "ops.backup_runs has restore_test ok=true" "[ \"\$(sql \"SELECT count(*) FROM ops.backup_runs WHERE kind='restore_test' AND ok\")\" = '1' ]"
check "the temporary server left nothing behind" "[ \"\$(b -- 'ls /tmp | grep -c restore-test')\" = '0' ]"
check "the production database was not touched (no rawaq_restore_test there)" "[ \"\$(sql \"SELECT count(*) FROM pg_database WHERE datname='rawaq_restore_test'\" postgres)\" = '0' ]"

echo "== S26.6 one damaged byte: restore-test.sh stops at the checksum"
OUT="$(b BACKUP_DIR=/work6 -- 'mkdir -p /work6/daily /work6/logs; cp -p /backups/daily/rawaq-*.dump /backups/daily/rawaq-*.sha256 /backups/daily/rawaq-*.manifest.json /work6/daily/
f=$(ls /work6/daily/*.dump); printf "Z" | dd of=$f bs=1 seek=100 conv=notrunc 2> /dev/null
restore-test.sh 2>&1; echo "rc=$?"; echo "tmp=$(ls /tmp | grep -c restore-test)"')"
echo "$OUT" | sed 's/^/    /'
check "fails at the checksum" "echo '$OUT' | grep -q 'CHECKSUM MISMATCH'"
check "exit 1 and no server was started" "echo '$OUT' | grep -q 'rc=1' && echo '$OUT' | grep -q 'tmp=0'"

echo "== S26.7 restore.sh: new database by default; production is refused (exit 2)"
OUT="$(b -- "restore.sh $DUMP" 2>&1)"; RC=$?
echo "$OUT" | sed 's/^/    /'
check "restore ok" "[ $RC -eq 0 ]"
check "a rawaq_restore_YYYYMMDD database exists with the data" "[ \"\$(sql \"SELECT count(*) FROM pg_database WHERE datname ~ '^rawaq_restore_[0-9]{8}\$'\" postgres)\" = '1' ]"
RESTORED="$(sql "SELECT datname FROM pg_database WHERE datname ~ '^rawaq_restore_[0-9]{8}\$'" postgres)"
check "the restored database has the 40 orders" "[ \"\$(sql 'SELECT count(*) FROM sales.orders' $RESTORED)\" = '40' ]"
sql "INSERT INTO identity.users VALUES (gen_random_uuid(), 'after the backup')" > /dev/null
b -- "restore.sh $DUMP --target rawaq" > /dev/null 2>&1; RC=$?
check "--target rawaq without the flag exits 2" "[ $RC -eq 2 ]"
check "and nothing changed in production" "[ \"\$(sql 'SELECT count(*) FROM identity.users')\" = '6' ]"
b -- "restore.sh $DUMP --target $RESTORED" > /dev/null 2>&1; RC=$?
check "an existing target is refused, not overwritten (exit 3)" "[ $RC -eq 3 ]"

echo "== S26.8 off-site: refused without a passphrase; encrypted and decryptable with one"
REMOTE=(BACKUP_OFFSITE_REMOTE=local-test 'RCLONE_CONFIG_LOCAL-TEST_TYPE=local' BACKUP_OFFSITE_PATH=/offsite)
OUT="$(b "${REMOTE[@]}" -- 'offsite.sh 2>&1; echo "rc=$?"; echo "uploaded=$(ls /offsite/daily 2>/dev/null | wc -l)"')"
echo "$OUT" | sed 's/^/    /'
check "refused (rc=1)" "echo '$OUT' | grep -q 'rc=1' && echo '$OUT' | grep -q 'BACKUP_ENCRYPTION_PASSPHRASE is empty'"
check "nothing uploaded" "echo '$OUT' | grep -q 'uploaded=0'"
check "kind=offsite ok=false recorded" "[ \"\$(sql \"SELECT count(*) FROM ops.backup_runs WHERE kind='offsite' AND NOT ok\")\" = '1' ]"
OUT="$(b "${REMOTE[@]}" "BACKUP_ENCRYPTION_PASSPHRASE=$PASSPHRASE" -- 'offsite.sh 2>&1; echo "rc=$?"; ls /offsite/daily
f=$(ls /offsite/daily/*.gpg | head -n1)
echo "magic=$(head -c 4 $f | od -An -tx1 | tr -d " ")"
printf "%s" "$BACKUP_ENCRYPTION_PASSPHRASE" | gpg --batch --quiet --pinentry-mode loopback --passphrase-fd 0 -d $f | sha256sum | cut -d" " -f1 | sed "s/^/decrypted=/"
echo "recorded=$(cut -d" " -f1 /backups/daily/rawaq-*.sha256 | head -n1)"
echo "plain_in_remote=$(grep -l PGDMP /offsite/daily/* 2>/dev/null | wc -l)"')"
echo "$OUT" | sed 's/^/    /'
check "upload ok (rc=0) with a .gpg file" "echo '$OUT' | grep -q 'rc=0' && echo '$OUT' | grep -q '\\.dump\\.gpg'"
DEC="$(echo "$OUT" | sed -n 's/^decrypted=//p')"; REC="$(echo "$OUT" | sed -n 's/^recorded=//p')"
check "decrypting gives the same sha256 as the backup" "[ -n '$DEC' ] && [ '$DEC' = '$REC' ]"
check "the remote holds no plain dump" "echo '$OUT' | grep -q 'plain_in_remote=0'"
check "kind=offsite ok=true recorded" "[ \"\$(sql \"SELECT count(*) FROM ops.backup_runs WHERE kind='offsite' AND ok\")\" = '1' ]"
b "${REMOTE[@]}" "BACKUP_ENCRYPTION_PASSPHRASE=$PASSPHRASE" -- "restore.sh /offsite/daily/$DUMP.gpg --target rawaq_from_offsite" > /dev/null 2>&1; RC=$?
check "restore.sh restores the encrypted copy (with its .sha256)" "[ $RC -eq 0 ] && [ \"\$(sql 'SELECT count(*) FROM sales.orders' rawaq_from_offsite)\" = '40' ]"

echo "== S26.9 Healthchecks.io: /start then ping on success, /fail on failure"
docker run -d --name "$HC" --network "$NET" --network-alias hc --entrypoint bash "$IMAGE" -c '
cat > /srv.sh <<"EOS"
#!/bin/sh
read -r line
echo "$line" >> /hits.log
printf "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK"
EOS
chmod +x /srv.sh; touch /hits.log
while true; do nc -l -p 8080 -e /srv.sh; done' > /dev/null
sleep 2
b BACKUP_DIR=/work9 BACKUP_HEALTHCHECK_URL=http://hc:8080/ping/rawaq-backup -- 'backup.sh' > /dev/null 2>&1
sleep 1
HITS="$(docker exec "$HC" cat /hits.log | tr -d '\r')"
echo "$HITS" | sed 's/^/    /'
check "GET /start came first" "echo '$HITS' | head -n1 | grep -q 'GET /ping/rawaq-backup/start'"
check "then the plain success ping" "echo '$HITS' | sed -n 2p | grep -q 'GET /ping/rawaq-backup HTTP'"
docker exec "$HC" sh -c ': > /hits.log'
b BACKUP_DIR=/work9b BACKUP_MIN_FREE_MB=999999999 BACKUP_HEALTHCHECK_URL=http://hc:8080/ping/rawaq-backup -- 'backup.sh' > /dev/null 2>&1
sleep 1
HITS="$(docker exec "$HC" cat /hits.log | tr -d '\r')"
echo "$HITS" | sed 's/^/    /'
check "a failure sends /start then POST /fail" "echo '$HITS' | grep -q 'GET /ping/rawaq-backup/start' && echo '$HITS' | grep -q 'POST /ping/rawaq-backup/fail'"

echo
echo "passed: $PASS, failed: $FAIL"
[ "$FAIL" -eq 0 ]
