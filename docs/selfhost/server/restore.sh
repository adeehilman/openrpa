#!/usr/bin/env bash
# Restore backup OpenFlow.
#   ./restore.sh <file.archive.gz> <db_tujuan>
# Contoh uji (aman, database terpisah):  ./restore.sh backups/openflow-20261209-140000.archive.gz openflow_restoretest
# Restore ke database utama "openflow" MENIMPA data (--drop per koleksi): harus diketik ulang sebagai konfirmasi,
# dan sebaiknya api dihentikan dulu:  docker compose stop api && ./restore.sh <file> openflow && docker compose start api
set -euo pipefail
cd "$(dirname "$0")"
FILE="${1:?pakai: ./restore.sh <file.archive.gz> <db_tujuan>}"
TARGET="${2:?sebutkan database tujuan, mis. openflow_restoretest}"
SRC_DB="openflow"
[ -r "$FILE" ] || { echo "File tidak ada: $FILE" >&2; exit 1; }
if [ "$TARGET" = "$SRC_DB" ]; then
  echo "PERINGATAN: ini akan MENIMPA database utama '$SRC_DB'."
  read -r -p "Ketik 'timpa openflow' untuk lanjut: " ans
  [ "$ans" = "timpa openflow" ] || { echo "Dibatalkan."; exit 1; }
  docker compose exec -T mongodb mongorestore --quiet --drop --archive --gzip < "$FILE"
else
  docker compose exec -T mongodb mongorestore --quiet --drop --archive --gzip \
    --nsFrom "${SRC_DB}.*" --nsTo "${TARGET}.*" < "$FILE"
fi
echo "OK  restore $FILE -> database '$TARGET'"
docker compose exec -T mongodb mongosh --quiet "$TARGET" --eval \
  'let n=0; db.getCollectionNames().forEach(c=>{n++}); print("koleksi: "+n+", users: "+db.users.countDocuments({}))'
