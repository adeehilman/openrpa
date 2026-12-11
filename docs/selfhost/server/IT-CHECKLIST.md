# Permintaan ke IT: server orchestrator RPA (OpenRPA + OpenCore)

**Tujuan.** Menjalankan orchestrator RPA open source (OpenIAP OpenCore 1.5.12.70) di jaringan internal, pengganti UiPath Orchestrator.
Developer RPA menyimpan workflow ke server; PC robot mengambil dan menjalankannya.
Dasar teknis dan bukti: TECH-STACK.md, SPEC.md. Semua akses lewat LAN/DNS internal. **Bisa berjalan penuh tanpa internet** (TECH-STACK §2f); HTTPS disarankan tapi opsional.

## A. Server aplikasi

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| A1 | VM Linux x86-64 | 2 vCPU / 4 GB RAM / 40 GB SSD (≤ 10 robot); 4 vCPU / 8 GB / 100 GB (≤ 50 robot). CPU harus mendukung **AVX** (syarat MongoDB ≥ 5) | Wajib |
| A2 | Docker Engine + Docker Compose v2 | Cara instalasi resmi OpenCore. Versi yang kami pakai hanya tersedia sebagai image Docker | Wajib (lihat pertanyaan Q1) |
| A3 | Akun Linux untuk tim RPA | Anggota grup `docker`, tanpa sudo penuh | Wajib |
| A4 | Cara membawa image saat instalasi/update | Pilih salah satu: (a) file image `docker save`/`docker load` yang dibawa tim RPA, tanpa internet; (b) registry mirror internal (Harbor/Nexus/Artifactory); (c) akses keluar ke `registry-1.docker.io`. Image: `openiap/openflow`, `mongo`, `rabbitmq` | Wajib salah satu, saat instal/update saja |
| A5 | Tidak ada akses internet saat operasional | Telemetri dimatikan (`enable_analytics=false`) | — |

## B. Database

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| B1 | **MongoDB ≥ 7.0** | OpenCore hanya mendukung MongoDB (tidak bisa PostgreSQL/SQL Server/Oracle/MySQL). 6.0 terbukti gagal (koleksi time-series) | Wajib |
| B2 | **Replica set** (boleh 1 node; 3 node untuk HA) | Wajib untuk change streams | Wajib |
| B3 | Database khusus, mis. `openrpa_prod` | OpenCore hanya menulis ke database ini (terbukti diuji) | Wajib |
| B4 | User DB dengan role **`readWrite` pada database itu saja** | Diuji: cukup untuk membuat koleksi, index, time-series, dan change stream. Tidak perlu `dbAdmin`/`clusterAdmin` | Wajib |
| B5 | Connection string | Format: `mongodb://<user>:<rahasia>@<host1>,<host2>,<host3>/<db>?replicaSet=<nama-rs>&authSource=<db>` (atau `tls=true`) | Wajib |
| B6 | Storage engine WiredTiger | Default MongoDB; syarat change streams | Wajib |
| B7 | Alternatif jika DBA tidak menyediakan MongoDB | MongoDB dijalankan sebagai container di VM A1 (seperti PoC); backup oleh tim RPA | — |

## C. Message broker

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| C1 | RabbitMQ 3.13 | Dijalankan sebagai container di VM A1 (default). Atau RabbitMQ perusahaan dengan **virtual host khusus**, mis. `amqp://<user>:<rahasia>@<host>/openrpa` (dianjurkan docs bila RabbitMQ dipakai bersama) | Wajib |

## D. Jaringan, DNS, sertifikat

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| D1 | Nama DNS internal | Satu A record, mis. `rpa.perusahaan.local` → IP VM / load balancer | Wajib |
| D2 | Wildcard DNS `*.rpa.perusahaan.local` | Hanya untuk Fase 4 (Node-RED/agent di server) | Tunda |
| D3 | Sertifikat TLS untuk `rpa.perusahaan.local` | Dari CA internal; CA dipercaya semua PC Windows (GPO). Format PEM (crt + key) untuk reverse proxy. Tanpa sertifikat: HTTP biasa di port 80, lalu lintas tidak terenkripsi (TECH-STACK §2f) | Disarankan |
| D4 | Firewall masuk | **TCP 443** (HTTPS) atau **TCP 80** (HTTP) dari subnet PC developer RPA dan PC robot ke VM. Tidak ada port lain dari LAN | Wajib |
| D5 | Reverse proxy / load balancer (jika memakai HTTPS atau milik perusahaan) | Harus meneruskan WebSocket (header `Upgrade`/`Connection`), `Host`, `X-Forwarded-Proto: https`; idle timeout ≥ 120 detik; tanpa buffering untuk path `/` | Wajib bila dipakai |
| D6 | Proxy web kantor / SSL inspection | Kecualikan `rpa.perusahaan.local` dari proxy & SSL inspection di PC client | Wajib bila ada proxy |
| D7 | Port internal (tidak dibuka ke LAN) | 3000 (api), 27017 (MongoDB), 5672 (RabbitMQ) hanya dalam VM / network Docker | Info |

## E. Akun dan login

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| E1 | Akun admin aplikasi | Dibuat saat instalasi (login lokal pertama), disimpan di vault perusahaan | Wajib |
| E2 | Role aplikasi `rpa-developers`, `rpa-users` | Dibuat oleh tim RPA di OpenCore | Info |
| E3 | Akun Windows khusus robot unattended (1 per PC robot) | Untuk auto-login sesi Windows (Fase 4) | Tunda |
| E4 | SSO (opsional) | OpenCore mendukung SAML/WS-Fed (ADFS), OAuth/OIDC (Azure AD/Entra ID). **Tidak ada LDAP langsung.** Jika diinginkan: app registration di Azure AD/ADFS untuk `https://rpa.perusahaan.local` | Opsional |

## F. PC client (developer RPA dan robot)

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| F1 | Instal OpenRPA 1.4.57 MSI **per-user** | Tidak butuh hak admin | Wajib |
| F2 | Izinkan DLL plugin di folder instalasi OpenRPA per-user | Plugin internal (mis. OpenRPA.UIKit) dari repo tim RPA | Wajib |
| F3 | Izinkan launcher PowerShell | Execution policy yang mengizinkan skrip launcher bertanda tangan (`RemoteSigned`/`AllSigned`) atau whitelist AppLocker/WDAC untuk skripnya | Wajib |
| F4 | Pengecualian antivirus/EDR (bila perlu) | Folder OpenRPA per-user (`%LOCALAPPDATA%`/`%APPDATA%\OpenRPA`, `Documents\OpenRPA`), karena RPA melakukan input keyboard/mouse otomatis | Kemungkinan |
| F5 | Akses ke `rpa.perusahaan.local` (HTTPS 443 atau HTTP 80) | D4 + D6 | Wajib |
| F6 | Robot unattended: auto-login sesi Windows, layar tidak terkunci saat jadwal | Fase 4 | Tunda |

## G. Operasional

| # | Permintaan | Detail | Wajib? |
|---|---|---|---|
| G1 | Lokasi backup di luar VM | NFS/SMB share atau object storage; ±2× ukuran DB × 14 hari. Backup = `mongodump` harian (uji PoC: 0.4 detik, 16 KB untuk data awal) | Wajib |
| G2 | Penyimpanan rahasia | Vault untuk `aes_secret` (kunci enkripsi data aplikasi; tanpa ini backup tidak bisa dibaca penuh), password DB, password RabbitMQ, password admin | Wajib |
| G3 | Monitoring | Cek HTTP `https://rpa.perusahaan.local/ui/login` = 200; disk < 80% | Disarankan |
| G4 | Lingkungan staging (opsional) | VM kecil untuk uji update sebelum produksi | Disarankan |

## Pertanyaan untuk IT

| # | Pertanyaan | Kenapa penting |
|---|---|---|
| Q1 | Apakah Docker Engine boleh dipasang di server? Jika tidak, apa yang diizinkan (Podman? Kubernetes?) | Tanpa container: versi 1.5.12.70 tidak bisa dipasang persis (source publik hanya s/d 1.5.12.68), harus build dari source, dan update/rollback jadi manual |
| Q2 | Versi Node.js berapa yang ada di server? | Image OpenCore memakai Node **20** (v20.20.0). Relevan hanya jika Q1 = tanpa Docker |
| Q3 | Database perusahaan jenis apa? Jika MongoDB: versi berapa, replica set atau bukan, bisa buat DB + user `readWrite` khusus? | Hanya MongoDB ≥ 7.0 replica set yang bisa dipakai |
| Q4 | Ada RabbitMQ perusahaan? Boleh pakai vhost sendiri, atau kami jalankan di VM sendiri? | RabbitMQ wajib |
| Q5 | Reverse proxy/load balancer apa yang standar (F5, nginx, IIS ARR, HAProxy)? Mendukung WebSocket? | OpenRPA memakai WebSocket persisten |
| Q6 | Apakah lalu lintas di LAN wajib terenkripsi? Jika ya: siapa yang menerbitkan sertifikat CA internal, format apa, berapa lama berlaku? | `wss://` butuh sertifikat yang dipercaya PC. Tanpa HTTPS juga bisa, tapi tidak terenkripsi |
| Q7 | Ada proxy/SSL inspection di PC client? | Bisa memutus WebSocket/login |
| Q8 | Kebijakan PowerShell & DLL tidak bertanda tangan di PC (AppLocker/WDAC)? Perlu code signing? | Launcher & plugin OpenRPA |
| Q9 | Server boleh akses Docker Hub, harus lewat registry mirror, atau sepenuhnya tanpa internet (image dibawa sebagai file)? | Instalasi & update |
| Q10 | SSO: Azure AD/Entra ID atau ADFS? Boleh app registration? | Login tanpa password lokal (opsional) |
| Q11 | Kebijakan backup & retensi, lokasi backup? | G1 |
| Q12 | Untuk robot unattended: boleh akun Windows khusus robot dengan auto-login? | Fase 4 |
