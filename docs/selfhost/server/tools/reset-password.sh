#!/usr/bin/env bash
# Reset password user OpenFlow langsung di MongoDB (darurat, mis. password admin hilang).
# Tidak butuh login. Hash bcrypt dibuat dengan bcryptjs di dalam container api (sama dengan OpenFlow).
# Pemakaian:  tools/reset-password.sh <username>          -> password diminta (tidak tampil)
#             NEW_PASS=... tools/reset-password.sh <user>  -> non-interaktif
set -euo pipefail
cd "$(dirname "$0")/.."
U="${1:?pakai: tools/reset-password.sh <username>}"
if [ -z "${NEW_PASS:-}" ]; then read -r -s -p "Password baru untuk $U: " NEW_PASS; echo; fi
[ ${#NEW_PASS} -ge 8 ] || { echo "Minimal 8 karakter" >&2; exit 1; }
HASH=$(printf '%s' "$NEW_PASS" | docker compose exec -T api /nodejs/bin/node -e \
  "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>require('/app/node_modules/bcryptjs').hash(s,12,(e,h)=>{if(e)process.exit(1);process.stdout.write(h)}))")
[[ "$HASH" == \$2* ]] || { echo "Gagal membuat hash" >&2; exit 1; }
docker compose exec -T mongodb mongosh --quiet openflow --eval "
  const r = db.users.updateOne({_type:'user', username:'$U'}, {\$set:{passwordhash:'$HASH'}});
  if (r.matchedCount !== 1) { print('User tidak ditemukan: $U'); quit(1) }
  print('Password $U diganti.')"
echo "Catatan: cache user di api bisa bertahan s/d 5 menit (cache_store_ttl_seconds); restart api jika perlu: docker compose restart api"
