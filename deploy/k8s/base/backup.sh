#!/bin/sh
# Nightly PostgreSQL dump with retention. Runs inside the pg-backup CronJob.
set -eu

BACKUP_DIR=${BACKUP_DIR:-/backups}
KEEP=${KEEP:-7}
STAMP=$(date -u +%Y%m%d-%H%M%S)
FILE="$BACKUP_DIR/${POSTGRES_DB}-${STAMP}.sql.gz"

export PGPASSWORD="$POSTGRES_PASSWORD"
pg_dump -h postgres -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-owner | gzip > "$FILE.tmp"
mv "$FILE.tmp" "$FILE" # never leave a half-written file that looks like a valid backup

# A dump of an empty or broken database is tiny: fail loudly instead of rotating good backups away.
SIZE=$(wc -c < "$FILE")
if [ "$SIZE" -lt 1024 ]; then
  echo "backup too small ($SIZE bytes): $FILE" >&2
  exit 1
fi

ls -1t "$BACKUP_DIR"/*.sql.gz | tail -n +$((KEEP + 1)) | xargs -r rm -f
echo "backup ok: $FILE ($SIZE bytes), keeping last $KEEP"
