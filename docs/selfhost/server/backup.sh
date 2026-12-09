#!/usr/bin/env bash
# Backup database OpenFlow (mongodump, gzip archive) ke ./backups/openflow-<timestamp>.archive.gz
# Pemakaian: ./backup.sh [jumlah_hari_simpan]   (default 14; backup lebih tua dihapus)
set -euo pipefail
cd "$(dirname "$0")"
KEEP_DAYS="${1:-14}"
DB="openflow"
mkdir -p backups
TS="$(date +%Y%m%d-%H%M%S)"
OUT="backups/${DB}-${TS}.archive.gz"
TMP="${OUT}.part"
# Dump di-stream langsung ke host (tidak ada file sementara di dalam container)
docker compose exec -T mongodb mongodump --quiet --db "$DB" --archive --gzip > "$TMP"
# Validasi: archive harus bisa dibaca mongorestore (dry run)
docker compose exec -T mongodb mongorestore --quiet --dryRun --archive --gzip < "$TMP"
mv "$TMP" "$OUT"
chmod 600 "$OUT"
echo "OK  $OUT  ($(du -h "$OUT" | cut -f1))"
# Rotasi
find backups -maxdepth 1 -name "${DB}-*.archive.gz" -mtime "+${KEEP_DAYS}" -print -delete | sed 's/^/hapus (>'"$KEEP_DAYS"' hari): /'
