# Backup container (spec 26): pg_dump on a schedule, retention, optional encrypted off-site copy, restore and the weekly restore test;
# from spec 28, the copy of the files bucket (files.sh).
# Same major version as the server (postgres:17), so pg_dump / pg_restore match it exactly. No port is published.
# rclone: the official static binary (the alpine package failed to unpack on some Docker hosts).
FROM rclone/rclone:1.68 AS rclone

FROM postgres:17-alpine

# bash + coreutils + jq: the scripts; flock: R3; tzdata: crond runs on Kuwait time; gnupg + rclone: the off-site copy; curl: Healthchecks.io pings.
RUN apk add --no-cache bash coreutils jq util-linux tzdata gnupg curl \
    && cp /usr/share/zoneinfo/Asia/Kuwait /etc/localtime \
    && echo "Asia/Kuwait" > /etc/timezone

ENV TZ=Asia/Kuwait \
    PGHOST=postgres \
    PGPORT=5432 \
    PGDATABASE=rawaq \
    BACKUP_DIR=/backups

COPY --from=rclone /usr/local/bin/rclone /usr/local/bin/rclone
COPY lib.sh backup.sh prune.sh offsite.sh files.sh restore.sh restore-test.sh cron-run.sh entrypoint.sh /usr/local/bin/
COPY crontab /etc/backup-crontab.template
RUN chmod 0755 /usr/local/bin/*.sh && mkdir -p /backups

VOLUME /backups
HEALTHCHECK --interval=60s --timeout=5s --start-period=10s --retries=3 CMD pidof crond > /dev/null || exit 1
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
