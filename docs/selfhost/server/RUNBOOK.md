# RUNBOOK: OpenFlow self-host PoC

Lokasi: `~/openflow-poc` di server rumah (Debian 13, Docker Engine 29.10, Compose v5.8).
Project compose: `openflow-poc` (container `openflow-poc-*`, volume `openflow-poc_*`, network `openflow-poc`).
Semua perintah di bawah dijalankan dari folder ini.

> **Grup docker:** user `adeehilman` sudah anggota grup `docker`, tapi sesi login yang dibuka sebelum itu belum
> membawa grupnya ("permission denied ... docker.sock"). Logout/login ulang, atau awali perintah dengan
> `sg docker -c "<perintah>"`.

## 1. Komponen

| Service | Image | Port | Data |
|---|---|---|---|
| `api` (OpenFlow/OpenCore: web UI, API, websocket OpenRPA) | `openiap/openflow:1.5.12.70` | `127.0.0.1:8480` → 3000 | di MongoDB |
| `mongodb` (replica set `rs0`) | `mongo:7.0` | internal saja | volume `openflow-poc_mongodb_data` |
| `rabbitmq` | `rabbitmq:3.13` | internal saja | volume `openflow-poc_rabbitmq_data` |

Konfigurasi: `docker-compose.yml` + `.env` (rahasia, chmod 600). Template: `.env.example`.
Semua data OpenFlow (user, role, workflow + versinya, workitem, file) ada di database MongoDB `openflow`.

## 2. Start / stop / status

```bash
docker compose up -d --wait        # start (menunggu semua healthy)
docker compose ps                  # status
docker compose stop                # stop tanpa menghapus container
docker compose down                # stop + hapus container (volume/data TETAP)
docker compose restart api         # restart OpenFlow saja
```
Semua service `restart: unless-stopped`, jadi ikut jalan lagi setelah server reboot.

**Mengganti domain publik** (mis. dari placeholder `rpa.example.com`):
```bash
nano .env                          # PUBLIC_DOMAIN=rpa.domainkamu.com
docker compose up -d --wait        # api dibuat ulang dengan domain baru
curl -s http://127.0.0.1:8480/config | grep -o '"wsurl":"[^"]*"'
```

**JANGAN** `docker compose down -v`: `-v` menghapus volume = menghapus seluruh data.

## 3. Update versi

1. Backup dulu: `./backup.sh`
2. Cek versi baru: tag bernomor di https://hub.docker.com/r/openiap/openflow/tags dan versi di `https://app.openiap.io/config`.
   **Jangan pakai `:latest`**: per 2026-12 `latest` masih 1.5.12.62, lebih tua dari 1.5.12.70.
3. Ubah `OPENFLOW_VERSION` di `.env` (dan catat di RESEARCH.md).
4. `docker compose pull && docker compose up -d --wait`
5. Uji: `python3 -I tools/ofapi.py verify`, buka web UI, hubungkan satu OpenRPA.
6. Rollback: kembalikan `OPENFLOW_VERSION` lama → `docker compose up -d`. Jika migrasi data membuat versi lama gagal: restore backup (§4).

MongoDB: naik satu major sekali jalan (7.0 → 8.0), set `featureCompatibilityVersion` sesudahnya:
```bash
docker compose exec mongodb mongosh --quiet --eval 'db.adminCommand({setFeatureCompatibilityVersion:"8.0",confirm:true})'
```
Uji dulu di salinan. Driver di image OpenFlow 1.5.12.70 = mongodb 4.11 (lihat RESEARCH.md §2).

## 4. Backup / restore

```bash
./backup.sh            # -> backups/openflow-YYYYMMDD-HHMMSS.archive.gz (simpan 14 hari)
./backup.sh 30         # simpan 30 hari
```
`backup.sh` memvalidasi archive dengan `mongorestore --dryRun` sebelum menyimpannya.

Uji restore (aman, ke database terpisah):
```bash
./restore.sh backups/openflow-<ts>.archive.gz openflow_restoretest
docker compose exec mongodb mongosh --quiet --eval 'db.getSiblingDB("openflow_restoretest").dropDatabase()'   # bersihkan
```

Restore ke database utama (menimpa; ada konfirmasi ketik ulang):
```bash
docker compose stop api
./restore.sh backups/openflow-<ts>.archive.gz openflow
docker compose start api
```

Jadwal harian (crontab user, jam 02:17):
```
17 2 * * * cd /home/adeehilman/openflow-poc && ./backup.sh 14 >> backups/backup.log 2>&1
```
Salin juga folder `backups/` ke mesin/disk lain. Backup di disk yang sama bukan backup.

> **Penting:** backup tanpa `.env` tidak lengkap. `AES_SECRET` dibutuhkan untuk membaca field terenkripsi.
> Simpan salinan `.env` di tempat aman (password manager / vault), terpisah dari backup database.

Diuji 2026-12-09: backup 12 KB → restore ke `openflow_restoretest` → jumlah dokumen per koleksi sama persis dengan `openflow`.

## 5. Akun dan role

Dibuat oleh `python3 -I tools/ofapi.py setup-poc` (idempotent; memakai API resmi `/local` → `/jwt` → `/api/v2`):

| Akun | Role |
|---|---|
| `rpaadmin` | admins (admin pertama, dibuat lewat login lokal pertama, cara resmi) |
| `dev1` | rpa-developers |
| `user1` | rpa-users |

```bash
python3 -I tools/ofapi.py verify     # login ketiga akun, tampilkan role
python3 -I tools/ofapi.py list       # daftar user & role
```
Lewat web UI: `Users` → Add User; `Roles` → tambah role/anggota.

## 6. Ganti / reset password

Masih bisa login admin: ganti di web UI (Users → user → password), atau isi variabel di `.env` lalu
```bash
python3 -I tools/ofapi.py set-password dev1 POC_DEV1_PASS
```

**Password admin hilang** (tanpa login, langsung ke MongoDB; hash bcrypt 12 rounds dibuat di container api):
```bash
tools/reset-password.sh rpaadmin      # password diminta tanpa tampil
docker compose restart api            # buang cache user (ttl 5 menit)
```
Diuji 2026-12-09 pada `user1`: password baru diterima, yang lama ditolak.

Jika semua admin terkunci dan user-nya terhapus: hapus dokumen provider "Local" di koleksi `config`, maka login lokal pertama berikutnya kembali membuat admin (perilaku di `LoginProvider.ts`). Ini langkah terakhir; backup dulu.

## 7. Log

```bash
docker compose logs -f api                 # OpenFlow (berwarna; tambahkan --no-color untuk file)
docker compose logs --since 1h mongodb
docker compose logs rabbitmq
```
Log container disimpan driver `json-file` Docker di `/var/lib/docker/containers/<id>/` (butuh root).
Di web UI: menu Console bisa menyalakan log tambahan (`log_websocket`, `log_database`, dll.).

## 8. Troubleshooting

| Gejala | Cek / perbaikan |
|---|---|
| `permission denied ... docker.sock` | Lihat catatan grup docker di atas |
| `api` restart terus | `docker compose logs api --tail 100`. Biasanya MongoDB belum PRIMARY atau RabbitMQ belum siap (docs: RabbitMQ bisa lambat start) |
| `mongodb` unhealthy | `docker compose exec mongodb mongosh --eval 'rs.status().members'`. Healthcheck meng-initiate `rs0` otomatis |
| Error `time-series collection ... metaField` di log api | MongoDB < 7.0. Pakai `MONGO_VERSION=7.0` (RESEARCH.md §2) |
| `/config` menunjukkan domain salah | `PUBLIC_DOMAIN` di `.env` → `docker compose up -d` |
| OpenRPA tidak tersambung lewat tunnel, tapi lokal OK | Uji `curl -i -H 'Connection: Upgrade' -H 'Upgrade: websocket' -H 'Sec-WebSocket-Version: 13' -H 'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==' http://127.0.0.1:8480/` harus `101`. Jika lokal 101 tapi publik gagal: tunnel tidak ke `http://localhost:8480`, atau WebSocket mati di Cloudflare |
| Login gagal setelah ganti `AES_SECRET` | Jangan ganti `AES_SECRET` setelah ada data. Kembalikan nilai lama dari salinan `.env` |
| Disk penuh | `docker system df`; `du -sh backups`; rotasi backup |

Pemeriksaan kesehatan cepat:
```bash
docker compose ps && curl -s -o /dev/null -w '%{http_code}\n' http://127.0.0.1:8480/ui/login && python3 -I tools/ofapi.py verify
```

## 9. Ukur sumber daya

```bash
tools/measure.sh idle 6        # 6 sampel docker stats + ukuran image/volume -> measurements/
tools/measure.sh client1 6     # saat 1 OpenRPA terhubung
```
