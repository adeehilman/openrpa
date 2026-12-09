#!/usr/bin/env bash
# Ukur sumber daya stack: docker stats (N sampel), ukuran image, ukuran volume.
# Pemakaian: tools/measure.sh [label] [sampel]   -> juga disimpan ke measurements/<label>-<ts>.txt
set -euo pipefail
cd "$(dirname "$0")/.."
LABEL="${1:-idle}"; N="${2:-6}"
mkdir -p measurements
OUT="measurements/${LABEL}-$(date +%Y%m%d-%H%M%S).txt"
{
  echo "# $LABEL  $(date -Is)  host: $(nproc) vCPU, $(free -h | awk '/Mem:/{print $2}') RAM"
  for i in $(seq 1 "$N"); do
    docker stats --no-stream --format '{{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.NetIO}}\t{{.BlockIO}}\t{{.PIDs}}' \
      $(docker compose ps -q); sleep 5
  done
  echo "# images"; for c in $(docker compose ps -q); do docker inspect -f '{{.Config.Image}}' "$c"; done | sort -u | while read -r img; do
    docker image ls "$img" --format '{{.Repository}}:{{.Tag}}\t{{.Size}}'; done
  echo "# volumes"; docker system df -v | awk '/^openflow-poc_/{print $1"\t"$NF}' || true
  echo "# backups"; du -sh backups 2>/dev/null || true
} | tee "$OUT"
