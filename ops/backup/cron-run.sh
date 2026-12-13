#!/bin/bash
# crond starts jobs with an empty environment. The container's own environment (PID 1) is handed to the script here, so PG*, BACKUP_*,
# RCLONE_CONFIG_* and the rest reach it. `env NAME=VALUE` also takes names that are not valid shell identifiers (RCLONE_CONFIG_LOCAL-TEST_TYPE).
set -euo pipefail
vars=()
while IFS= read -r -d '' entry; do
    vars+=("$entry")
done < /proc/1/environ
exec env "${vars[@]}" "/usr/local/bin/$1"
