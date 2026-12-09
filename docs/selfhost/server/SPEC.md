# SPEC: kebutuhan server RPA (OpenRPA + OpenCore)

Sumber: PoC `openrpa.adehilman.my.id`, diukur 2026-12-09. File mentah: `measurements/idle-*.txt`.
**Terukur** = hasil `docker stats`, `docker system df`, `db.stats()`, `du` di PoC. **Perkiraan** = dihitung dari asumsi di §4 (bukan hasil ukur).
Detail komponen dan bukti: [TECH-STACK.md](TECH-STACK.md).

## 1. Tabel spesifikasi

| Item | PoC (terukur) | Rekomendasi 10 robot (perkiraan) | Rekomendasi 50 robot (perkiraan) |
|---|---|---|---|
| OS | Debian GNU/Linux 13, kernel 6.12, x86-64 | Linux x86-64 yang didukung Docker Engine (mis. Debian 12/13, Ubuntu 22.04/24.04, RHEL 9) | sama |
| vCPU | Host 4 vCPU (i7-7600U, AVX). Pemakaian stack idle (median 6 sampel, 100% = 1 core): api 0.3%, mongodb 2.1%, rabbitmq 0.6%. Lonjakan sesaat: api 19%, mongodb 61%, rabbitmq 100% (1 sampel) | **2 vCPU** dengan AVX | **4 vCPU** dengan AVX |
| RAM | Stack idle **±490 MiB**: api 203–218 MiB, mongodb 132–140 MiB, rabbitmq 132–165 MiB. Saat beban: **belum diukur** | **4 GB** | **8 GB** |
| Disk (data + backup) | Image 2.64 GB (openflow 1.11 GB, mongo 1.19 GB, rabbitmq 0.34 GB). Volume MongoDB 318.6 MB = journal WiredTiger 301 MB + data 3.7 MB (`openflow`: data 104 KB, storage 272 KB, index 424 KB, 101 dokumen). Volume RabbitMQ 0.2 MB. Backup 16 KB/file | **40 GB SSD** + ruang backup terpisah ≥ 10 GB | **100 GB SSD** + ruang backup terpisah ≥ 50 GB |
| Docker / Compose versi | Docker Engine 29.10.1 (API 1.57), Compose v5.8.1 | Docker Engine + plugin Compose v2 (versi terbaru yang didukung OS) | sama |
| OpenCore versi | `openiap/openflow:1.5.12.70` (= versi app.openiap.io), digest `sha256:d85fcd66…9175f` | sama (pin tag + digest) | sama |
| MongoDB versi + replica set | 7.0.50, replica set `rs0` 1 node, tanpa auth (hanya network internal) | ≥ 7.0, replica set (boleh 1 node), auth, user `readWrite` di DB khusus | ≥ 7.0, replica set **3 node** disarankan untuk HA ([Deployment Models](https://docs.openiap.io/docs/architecture/Deployment%20Models%20&%20Environments.html)) |
| RabbitMQ versi / tidak dipakai | 3.13.7, 1 node, user non-default | 3.13, 1 node (wajib, lihat TECH-STACK §2c) | 3.13, 1 node; cluster bila butuh HA |
| Port masuk | Tidak ada port ke LAN. `127.0.0.1:8480 → 3000` untuk Cloudflare Tunnel (TLS di Cloudflare) | **TCP 443** (HTTPS, disarankan) atau **TCP 80** (HTTP) dari subnet PC developer/robot. 27017/5672/3000 internal saja | sama |
| Internet keluar | Operasional: tidak ada koneksi keluar dari api (snapshot). Saat update: Docker Hub | **Tidak wajib.** Operasional tanpa internet. Update: file image (`docker save`/`docker load`), registry mirror internal, atau Docker Hub | sama |

Catatan pembacaan CPU: angka `docker stats` dihitung per core (100% = 1 core penuh). Lonjakan idle berasal dari housekeeping/heartbeat.

## 2. Yang belum diukur (dan kenapa)

| Pengukuran | Status | Alasan |
|---|---|---|
| `docker stats` saat login OpenRPA, buka/simpan workflow, jalankan workflow lewat agent | **Belum diukur** | Uji client ditunda (butuh PC Windows). Langkah di CLIENT.md §5 |
| Durasi restore | **Belum diukur** | Uji restore tambahan tidak diizinkan di sesi ini. Restore sebelumnya (ke DB `openflow_restoretest`) berhasil, isi identik, tapi tidak diukur waktunya |
| Beban 10/50 robot | **Belum diukur** | Hanya ada 0 client terhubung saat pengukuran |
| Ukuran data per robot per hari | **Belum diukur** | Belum ada workflow yang dijalankan |

## 3. Operasional (terukur)

| Item | Nilai |
|---|---|
| Backup | `backup.sh`: `mongodump --gzip --archive` di-stream ke host, divalidasi `mongorestore --dryRun`. 3 kali uji: **0.35–0.40 detik**, hasil **16 KB** (database 101 dokumen) |
| Restore | `restore.sh <file> <db>`: ke DB terpisah (aman) atau ke DB utama (konfirmasi ketik ulang). Uji sebelumnya: jumlah dokumen per koleksi identik. Durasi: belum diukur |
| Update | Pin tag bernomor + digest; `docker compose pull && up -d`; rollback = tag lama + restore bila perlu. Lihat RUNBOOK.md §3 |
| Akun | `rpaadmin` (admins), `dev1` (rpa-developers), `user1` (rpa-users). Akun robot unattended: **belum dibuat** |
| Restart | `restart: unless-stopped` untuk semua service; healthcheck di ketiga service |

## 4. Asumsi perkiraan 10 dan 50 robot

Dasar terukur: stack idle ±490 MiB RAM, CPU median ≤ 2.1% dari 1 core per service.
Dasar dokumentasi ([Requirements](https://docs.openiap.io/docs/flow/Requirements.html)): RabbitMQ 200–300 MB, tiap api node 200–300 MB, Traefik 100–200 MB, tiap Node-RED 120–250 MB, MongoDB "as much ram as possible, but at least 200mb", minimum total 1 GB, alokasi disk minimal 10 GB.

Asumsi (belum diverifikasi; ganti setelah uji beban):
1. Tiap OpenRPA = 1 koneksi WebSocket persisten ke api, ping tiap 10 detik. Asumsi **5–10 MB RAM per client** di api.
2. Beban DB utama dari robot: dokumen `openrpa_instances`, `audit`, history versi workflow. Asumsi **≤ 1 MB data per robot per hari**.
3. MongoDB diberi RAM cukup untuk cache WiredTiger (default MongoDB: 50% dari (RAM − 1 GB)).
4. 1 node api cukup sampai 50 robot. Lebih dari 1 node butuh `enable_openflow_amqp=true` ([Configuration Values](https://docs.openiap.io/docs/flow/ConfigurationValues.html)).
5. Fase 4 menambah ±2 Node-RED (angka docs).
6. Journal MongoDB ±300 MB tetap (terukur di PoC).

Hitungan:
- **10 robot.** RAM: 0.5 GB (stack) + 0.1 GB (client) + 1 GB (cache MongoDB) + 1 GB (OS) + cadangan → 4 GB. Disk: image 2.7 GB + data ±3.6 GB/tahun + journal 0.3 GB + log → 40 GB cukup ±5 tahun.
- **50 robot.** RAM: 0.5 + 0.5 (client) + 2–3 GB (cache MongoDB) + 0.5 GB (2 Node-RED) + 1 GB (OS) + cadangan → 8 GB. Disk: data ±18 GB/tahun → 100 GB.
- Jika MongoDB disediakan DBA di server terpisah: server aplikasi cukup 2 vCPU / 2–4 GB RAM / 20 GB disk; kebutuhan RAM & disk MongoDB pindah ke server DB.
- Backup: ±2× ukuran DB × jumlah hari simpan (14 hari default).
