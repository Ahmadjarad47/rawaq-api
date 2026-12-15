#!/bin/sh
# Part 28 (spec 28 section 2.4): sets MinIO up for the API with the root keys. Safe to run again on a server that is already set up.
#   - bucket rawaq-files: private (no anonymous access), versioned; noncurrent versions expire after 30 days and orphan delete markers are removed (lifecycle.json);
#   - policy rawaq-api (api-policy.json): get, put and delete objects of rawaq-files and list it. MinIO lets s3:DeleteObject remove a given version unless
#     s3:DeleteObjectVersion is denied, so the policy denies it: the API cannot erase the history, only the lifecycle does;
#   - policy rawaq-backup (backup-policy.json): get and list only (the offsite copy of part 26).
# Reads MINIO_URL, MINIO_ROOT_USER, MINIO_ROOT_PASSWORD, MINIO_API_KEY, MINIO_API_SECRET, MINIO_BACKUP_KEY and MINIO_BACKUP_SECRET; the JSON files are in /ops.
# Runs in the MinIO server image, which ships sh and mc (the minio-client image has mc as its entrypoint and no shell).
set -eu

: "${MINIO_URL:?}" "${MINIO_ROOT_USER:?}" "${MINIO_ROOT_PASSWORD:?}"
: "${MINIO_API_KEY:?}" "${MINIO_API_SECRET:?}" "${MINIO_BACKUP_KEY:?}" "${MINIO_BACKUP_SECRET:?}"

mc alias set rawaq "$MINIO_URL" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"
mc mb --ignore-existing rawaq/rawaq-files
mc anonymous set none rawaq/rawaq-files
mc version enable rawaq/rawaq-files
mc ilm import rawaq/rawaq-files < /ops/lifecycle.json
mc admin policy create rawaq rawaq-api /ops/api-policy.json
mc admin policy create rawaq rawaq-backup /ops/backup-policy.json
mc admin user add rawaq "$MINIO_API_KEY" "$MINIO_API_SECRET"
mc admin policy attach rawaq rawaq-api --user "$MINIO_API_KEY"
mc admin user add rawaq "$MINIO_BACKUP_KEY" "$MINIO_BACKUP_SECRET"
mc admin policy attach rawaq rawaq-backup --user "$MINIO_BACKUP_KEY"
