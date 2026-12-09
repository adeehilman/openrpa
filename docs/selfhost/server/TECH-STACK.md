# TECH-STACK: OpenRPA + OpenCore (OpenFlow) self-host

Dokumen ini menjelaskan komponen yang dibutuhkan untuk menjalankan orchestrator RPA berbasis OpenRPA + OpenIAP OpenCore
di server sendiri, berdasarkan PoC yang **sedang berjalan** di `https://openrpa.adehilman.my.id` (diinventaris 2026-12-09).

Cara membaca bukti:
- **[uji]**: dibuktikan dengan pengujian di server PoC (log/perintah ada di bagian terkait).
- **[kode]**: dibaca dari kode yang benar-benar berjalan (`/app/dist` di image `openiap/openflow:1.5.12.70`) atau kode OpenRPA di repo ini.
- **[docs]**: dikutip dari dokumentasi resmi (link disertakan).
- **belum diverifikasi**: alasan ditulis.

## Ringkasan: Wajib / Opsional / Tidak dipakai

| Komponen | Status untuk Fase 1–3 | Catatan singkat |
|---|---|---|
| **OpenCore (API + web UI + WebSocket)** 1.5.12.70 | **Wajib** | Satu proses Node.js 20. Dikirim resmi sebagai image Docker |
| **MongoDB ≥ 7.0, replica set** | **Wajib** | Satu-satunya database yang didukung. Replica set wajib (change streams). 6.0 terbukti error |
| **RabbitMQ** 3.x | **Wajib** (praktis) | Server tetap start tanpa RabbitMQ, tapi antrean robot (invoke dari web/Node-RED/jadwal, role robot) bergantung padanya |
| Docker Engine + Compose | **Sangat disarankan** | Satu-satunya cara instalasi produksi yang didokumentasikan; versi 1.5.12.70 hanya tersedia sebagai image |
| Reverse proxy TLS (Traefik/nginx/IIS ARR/load balancer) | **Disarankan** (wajib bila memakai HTTPS) | Untuk HTTPS + WebSocket di 443. Tanpa HTTPS, OpenCore bisa melayani HTTP langsung di port 80 (§2f). Di PoC peran ini diambil Cloudflare Tunnel |
| Akses internet | **Tidak wajib** | Operasional tanpa internet. Pasang/update lewat file image atau registry internal (§2f) |
| Node-RED / agent | Opsional, **tunda ke Fase 4** | Untuk jadwal & trigger. Butuh Traefik + wildcard DNS + akses Docker socket |
| Grafana / OpenTelemetry (stack premium) | **Tidak dipakai** | Fitur berlisensi |
| Redis (cache) | **Tidak dipakai** | Opsional; default cache in-memory |
| Login federasi (SAML/OIDC: ADFS, Azure AD) | Opsional | Gratis di kode; PoC memakai login lokal |
| Modul EE (OpenAPI, Forms, Git server, Workspaces, dll.) | **Tidak dipakai** | Butuh lisensi berbayar |

## 1. Inventaris stack PoC yang berjalan

Host: Debian GNU/Linux 13 (kernel 6.12), Intel i7-7600U (4 vCPU), 7.6 GiB RAM, Docker Engine 29.10.1, Compose v5.8.1.
Project compose: `openflow-poc`. Konfigurasi lengkap (rahasia disensor): [`inventory/compose-config.sanitized.yml`](inventory/compose-config.sanitized.yml).

| Service | Image : tag | Digest | Fungsi | Port internal | Port ke host | Volume | Restart |
|---|---|---|---|---|---|---|---|
| `api` | `openiap/openflow:1.5.12.70` | `sha256:d85fcd6650113e5d9db71e3edd50648202a7e78dbec2ecaf6e8bdc9b82f9175f` | OpenCore: web UI, API, WebSocket OpenRPA, login | 3000 (HTTP/WS/REST), 50051 (gRPC), 8080 (web frontend internal) **[uji: /proc/net/tcp]** | `127.0.0.1:8480 → 3000` | tidak ada (semua data di MongoDB) | `unless-stopped` |
| `mongodb` | `mongo:7.0` (7.0.50) | `sha256:9cd8fe3671ece58fce719a18daf16aab516a971f5f5ba59bed330ae10778c20f` | Database (replica set `rs0`, 1 node) | 27017 | tidak ada | `openflow-poc_mongodb_data` → `/data/db` | `unless-stopped` |
| `rabbitmq` | `rabbitmq:3.13` (3.13.7) | `sha256:87178a0ee3e2f52980ba356d38646ed1056705ff2d5ff281f8965456eaa0c1e3` | Message broker (antrean robot, pesan antar-komponen) | 5672 (AMQP) | tidak ada | `openflow-poc_rabbitmq_data` → `/var/lib/rabbitmq` | `unless-stopped` |

Debug port Node.js 5858 (default image, tanpa autentikasi) **dimatikan** (`command: ["index.js"]`).
Container lain di host (portainer, redroid, suwayomi) tidak terkait dan tidak disentuh.

### Environment variable per service

| Service | Variabel | Wajib? | Nilai di PoC |
|---|---|---|---|
| api | `domain` | Wajib | `openrpa.adehilman.my.id` (hostname publik, tanpa skema) |
| api | `protocol` | Wajib di belakang TLS | `https` |
| api | `port` | Wajib | `3000` (port 80/443/3000 tidak ditulis ke URL publik, [kode: `Config.baseurl()`]) |
| api | `mongodb_url` | Wajib | `mongodb://mongodb:27017/?replicaSet=rs0` (di perusahaan: `mongodb://<user>:<rahasia>@<host>/<db>?replicaSet=<rs>&authSource=<db>`) |
| api | `mongodb_db` | Wajib | `openflow` (bebas, mis. `openrpa_poc`, [uji §3b]) |
| api | `amqp_url` | Wajib | `amqp://openflow:<rahasia>@rabbitmq?frameMax=0x2000` |
| api | `aes_secret` | Wajib | `<rahasia>`. Kunci enkripsi; **tidak boleh berubah** setelah ada data |
| api | `cookie_secret` | Wajib (keamanan) | `<rahasia>`. Default-nya hardcoded di source |
| api | `oidc_cookie_key` | Disarankan | `<rahasia>` |
| api | `enable_analytics` | Opsional | `false` (default `true` = kirim statistik anonim ke OpenIAP) |
| rabbitmq | `RABBITMQ_DEFAULT_USER` | Wajib (ganti default guest) | `openflow` |
| rabbitmq | `RABBITMQ_DEFAULT_PASS` | Wajib | `<rahasia>` |
| mongodb | (tidak ada) | | Argumen: `--bind_ip_all --replSet rs0` |

Daftar lengkap opsi: [docs Configuration Values](https://docs.openiap.io/docs/flow/ConfigurationValues.html).
Nilai rahasia hanya ada di `.env` (chmod 600) di server PoC.

## 2. Jawaban untuk keputusan IT

### a. Apakah Docker wajib? Bisakah jalan langsung di Node.js?

**Jawaban: secara teknis tidak wajib, tapi Docker satu-satunya jalur yang didukung untuk versi yang kita pakai. Rekomendasi: pakai Docker.**

Bukti:
- Image resmi dibangun dari `node:20` dan dijalankan di `gcr.io/distroless/nodejs20-debian12` ([Dockerfile](https://github.com/openiap/opencore/blob/master/Dockerfile)). Versi Node di container: **v20.20.0** [uji: `node --version` di container].
- Cara non-Docker yang didokumentasikan hanya "**Developer setup**" ([Build from source](https://docs.openiap.io/docs/flow/Build-from-source.html)): clone repo, `npm i`, NodeJS 18, VS Code, lalu **build web frontend terpisah** (`openiap/core-web`) ke folder `/public`. Tidak ada panduan produksi non-Docker.
- **Source versi yang kita pin tidak publik.** Branch GitHub `1.5.12` berhenti di **1.5.12.68** (2026-06-02); 1.5.12.69 dan .70 hanya ada sebagai image Docker Hub [uji: GitHub API]. Paket npm `@openiap/openflow` terakhir 1.4.35 (2023), `@openiap/core` tidak ada di npm [uji: registry npm].
- Docs deployment resmi hanya menyebut Docker Compose (single server) dan Kubernetes/Helm ([Deployment Models](https://docs.openiap.io/docs/architecture/Deployment%20Models%20&%20Environments.html)).

Konsekuensi tanpa Docker:
| Aspek | Dengan Docker | Tanpa Docker (Node.js langsung) |
|---|---|---|
| Versi | Pin persis (tag + digest) | Hanya bisa versi yang source-nya publik (≤ 1.5.12.68); berbeda dari app.openiap.io |
| Node.js | Dibawa image (20.x) | Server harus Node **20** (docs dev menyebut 18; image memakai 20) **[kombinasi lain belum diverifikasi]** |
| Web UI | Sudah di dalam image | Build `core-web` sendiri |
| Update/rollback | Ganti tag, `compose up` | Build ulang dari source; rollback manual |
| Dukungan vendor/komunitas | Jalur yang didokumentasikan | "Developer setup"; tidak ada panduan produksi |
| MongoDB/RabbitMQ | Bisa ikut dalam compose | Harus disediakan terpisah juga |

Alternatif yang **belum diverifikasi**: menyalin folder `/app` dari image lalu menjalankannya dengan Node 20 di host. Tidak didokumentasikan; modul native mungkin terikat ke Debian 12/glibc image.

### b. Database

| Pertanyaan | Jawaban | Bukti |
|---|---|---|
| Hanya MongoDB? | **Ya.** Tidak ada driver DB lain di kode (hanya `mongodb` 4.11.0) | [kode] tidak ada pg/mysql/mssql/oracle; [docs Architecture Overview](https://docs.openiap.io/docs/architecture/Architecture%20Overview.html): "MongoDB Replica Set Stores events, metadata, workflow definitions…" |
| Versi minimum | **7.0** (terbukti). 6.0 gagal | [uji] di 6.0 housekeeping error `MongoServerError code 72: Cannot perform an update or delete on a time-series collection when querying on a field that is not the metaField 'userid'`; hilang di 7.0.50. Koleksi `audit` dan `dbusage` dibuat sebagai time-series [kode: `HouseKeeping.js:160,209`]. 8.x **belum diuji** |
| Wajib replica set? | **Ya** (boleh 1 node) | [docs Architecture Overview]: "A replica-set configuration is required to support MongoDB change streams". [kode] `this.db.watch(...)` (`DatabaseConnection.js:586`). [docs MongoDB](https://www.mongodb.com/docs/v7.0/changeStreams/): "Change streams are available for replica sets and sharded clusters". Uji tanpa replica set **tidak dijalankan** (belum diizinkan) |
| Hak akses user DB | **`readWrite` pada database itu cukup** | [uji §3b di bawah]. [docs MongoDB built-in roles](https://www.mongodb.com/docs/v7.0/reference/built-in-roles/): `readWrite` mencakup `changeStream`, `createCollection`, `createIndex`, `dropIndex`, `renameCollectionSameDB`, `insert`, `update`, `remove`. Change stream tingkat database butuh `find` + `changeStream` di semua koleksi non-system ([docs](https://www.mongodb.com/docs/v7.0/changeStreams/#access-control)), sudah tercakup. Tidak ada perintah admin/cluster di kode [kode: tidak ada `admin()`/`serverStatus`/`listDatabases`] |
| MongoDB eksternal via URL + DB khusus (`openrpa_poc`)? | **Ya** | [uji §3b] |
| Storage engine | WiredTiger | [docs MongoDB change streams]: wajib WiredTiger |
| CPU | x86-64 dengan **AVX** untuk MongoDB ≥ 5 | [docs DockerCompose Troubleshooting](https://docs.openiap.io/docs/flow/DockerCompose.html) |

**§3b Uji hak akses minimum** (2026-12-09, project terpisah `openflow-test`, sudah dihapus; compose: [`inventory/test-readwrite.compose.yml`](inventory/test-readwrite.compose.yml)):
- MongoDB 7.0 dengan autentikasi + keyFile, replica set `rs0`. User aplikasi `ofapp` dibuat di DB `openrpa_poc` dengan **hanya** `roles: [{role: "readWrite", db: "openrpa_poc"}]`.
- OpenCore 1.5.12.70: `mongodb_url=mongodb://ofapp:<rahasia>@mongo:27017/openrpa_poc?replicaSet=rs0&authSource=openrpa_poc`, `mongodb_db=openrpa_poc`.
- Hasil: start normal, `ensureindexes completed`, admin pertama dibuat lewat `/local` (302), JWT OK, insert user + role OK, simpan workflow ke koleksi `openrpa` lalu update → `_version 1`, `openrpa_hist` berisi 2 versi. Koleksi yang dibuat: `dbusage(time-series) config audit(time-series) users config_hist users_hist openrpa openrpa_hist`. Database lain di server: hanya `admin, config, local, openrpa_poc` (tidak ada yang ditulis di luar DB aplikasi). Change stream aktif: 1, dijalankan oleh `ofapp@openrpa_poc`. Error otorisasi di log: **0**.

Jika database perusahaan **bukan MongoDB**: OpenCore tidak bisa memakainya. Perlu MongoDB terpisah (di container yang sama, atau instance MongoDB yang dikelola DBA).

### c. RabbitMQ

**Jawaban: wajib untuk pemakaian RPA yang lengkap. OpenCore memang tetap start tanpa RabbitMQ, tapi fungsi antrean robot hilang.**

| Bukti | Isi |
|---|---|
| [docs Architecture Overview] | RabbitMQ Message Broker adalah "Core Component": "Manages asynchronous messaging between components… Queues and exchanges are provisioned on-demand via the OpenCore API" |
| [docs Deployment Models] | Single-server: "All services (API, web UI, RabbitMQ, MongoDB replica set) on one host" |
| [kode OpenCore `index.js`] | Gagal konek ke RabbitMQ hanya dicatat sebagai error; `amqpwrapper.connect` mencoba ulang tiap 1 detik. **Tidak** menghentikan proses (berbeda dengan MongoDB: `process.exit(404)`) |
| [kode OpenCore `Messages/Message.js`] | Perintah `registerqueue`, `registerexchange`, `queuemessage` bergantung pada RabbitMQ |
| [kode OpenRPA `RobotInstance.cs:1928`] | Setiap login, robot mendaftarkan antrean `user._id` + antrean tiap role yang `rparole=true` |
| [kode OpenRPA] | `QueueMessage` dipakai untuk: invoke workflow dari web/Node-RED/robot lain, balasan invoke (`Tracing.cs`), detector (`AgentWindow.xaml.cs:416`), aktivitas `InvokeOpenFlow` |

Yang hilang tanpa RabbitMQ (berdasarkan kode; **uji tanpa RabbitMQ belum dijalankan**, tidak diizinkan):
- Menjalankan workflow di robot dari luar (tombol "Invoke OpenRPA" di web, jadwal/trigger Node-RED, Fase 4).
- Distribusi pekerjaan ke grup robot (role RPA).
- Detector/trigger dan aktivitas `InvokeOpenFlow`.
- Yang **kemungkinan** tetap jalan: login, simpan/buka workflow, Play manual di PC (eksekusi lokal). **Belum diverifikasi.**

Sumber daya RabbitMQ terukur: ±132–165 MiB RAM idle, 0.2 MB volume.

### d. Komponen lain

| Komponen | Fase 1–3 (developer publish, user menjalankan robot) | Fase 4 (jadwal, unattended) | Bukti |
|---|---|---|---|
| Traefik | Tidak perlu jika ada reverse proxy lain | Perlu bila OpenCore menjalankan agent/Node-RED sebagai container (routing `nama.domain`) | [docs DockerCompose](https://docs.openiap.io/docs/flow/DockerCompose.html): "Each agent started inside OpenCore, will be listening at username.localhost.openiap.io" |
| Node-RED (`openiap/noderedagent`) | Tidak | Ya, untuk jadwal/trigger | [docs Requirements](https://docs.openiap.io/docs/flow/Requirements.html): 120–250 MB RAM per Node-RED |
| Agent (`openiap/nodeagent`, dll.) | Tidak | Opsional | OpenCore butuh akses Docker socket untuk menjalankannya (di PoC **tidak** di-mount: log `Docker not detected`) |
| Grafana / OpenTelemetry | Tidak | Tidak (berlisensi) | [docs DockerCompose]: premium version "cannot run with other domains, without a valid license" |
| Redis | Tidak | Tidak | Default `cache_store_type=memory` ([Configuration Values]) |
| Mosquitto (MQTT) | Tidak | Tidak | Hanya ada di contoh compose lain |

### e. Jaringan

| Item | Nilai | Bukti |
|---|---|---|
| Port masuk dari PC client | **TCP 443** (HTTPS + WebSocket), atau **TCP 80** bila memakai HTTP biasa (§2f) | Semua lalu lintas OpenRPA lewat satu host |
| Path WebSocket OpenRPA 1.4.57 | `wss://<host>/` (root `/`) | [uji] upgrade ke `/` → `101 Switching Protocols` (lokal dan lewat `https://openrpa.adehilman.my.id/`); [kode OpenRPA `Config.cs:18`] `wsurl` |
| Endpoint HTTP yang dipanggil OpenRPA | `/config`, `/AddTokenRequest` (POST), `/Login?key=…` (dibuka di browser), `/GetTokenRequest?key=…` | [kode OpenRPA `global.cs:45`, `RobotInstance.cs:1230–1244`] |
| Client protokol baru (opsional) | `/ws/v2` (WebSocket), `/api/v2` (REST), gRPC 50051 | [uji] `/ws/v2` → 101; gRPC tidak dipakai OpenRPA 1.4.57 |
| Port internal (jangan dibuka ke LAN) | 3000 (api di belakang proxy), 27017, 5672 | |
| Reverse proxy | Harus meneruskan header `Upgrade`/`Connection`, `Host`, `X-Forwarded-Proto`; timeout idle > interval ping | Server ping client tiap 10 s (`ping_clients_interval` default 10000 ms) dan memutus client setelah 60 s tanpa respons (`client_heartbeat_timeout`) ([Configuration Values]) |
| HTTPS/sertifikat | **Opsional, disarankan.** Bila memakai `wss://`, sertifikat dari CA internal harus dipercaya Windows (GPO). Tanpa HTTPS: `ws://` di port 80 (§2f) | URL publik OpenCore hanya port 80/443 ([docs DockerCompose: "Only port 80 or 443 is supported"]) |
| DNS | 1 nama (A record). Wildcard `*.<nama>` hanya untuk agent/Node-RED (Fase 4) | [docs DockerCompose: custom domain names] |
| Internet saat operasional | **Tidak diperlukan** | [uji] snapshot koneksi container api: hanya ke MongoDB (27) dan RabbitMQ (1), tidak ada koneksi keluar. `enable_analytics=false`. Pemantauan lebih panjang **belum dilakukan** |
| Internet saat update | **Tidak wajib.** Image bisa dibawa sebagai file (`docker save`/`docker load`) atau lewat registry mirror internal. Bila ada internet: `registry-1.docker.io` (+ CDN Docker Hub) | §2f |

### f. Jaringan terisolasi (tanpa internet) dan HTTPS opsional

**Jawaban: bisa berjalan penuh di jaringan internal tanpa internet. HTTPS disarankan, tapi tidak wajib.** Ini salah satu kelebihan utama dibanding UiPath Automation Cloud.

| Kebutuhan | Cara tanpa internet | Bukti |
|---|---|---|
| Operasional sehari-hari | Tidak ada koneksi keluar. `enable_analytics=false` | [uji] snapshot koneksi container api (§2e) |
| Pasang/update image server | `docker save` di mesin yang punya internet → salin file `.tar` → `docker load` di server; atau registry mirror internal | Fitur standar Docker |
| Installer OpenRPA (MSI) | Dari share internal | — |
| Update plugin di PC | Launcher v2 `updateSource` = folder/share internal (`latest.json` + zip) | [uji CI] `tools/launcher-tests/Test-Launcher.ps1` langkah 5 |
| Build plugin | GitHub Actions butuh internet. Alternatif: build dengan msbuild di PC developer atau build server internal, lalu taruh di share | — |
| Login | Login lokal OpenCore, atau ADFS internal. Azure AD/Entra ID butuh internet | — |

**Pilihan HTTPS**

| Opsi | Setting | Kapan dipakai | Konsekuensi |
|---|---|---|---|
| A. HTTP biasa (`ws://`) | OpenCore: `protocol=http`, port 80. PC: `wsurl = ws://rpa.perusahaan.local/` | PoC, atau LAN yang sudah tertutup/tersegmentasi | Tanpa sertifikat dan tanpa reverse proxy. Token login dan password lewat jaringan **tanpa enkripsi**: perangkat lain di segmen yang sama bisa menyadapnya. **Belum diuji end-to-end** |
| B. HTTPS dengan CA internal (`wss://`) | Reverse proxy + sertifikat dari CA internal, dipercaya PC lewat GPO | **Disarankan untuk produksi** | Perlu sertifikat dan reverse proxy. Lalu lintas terenkripsi |
| C. HTTPS self-signed | Reverse proxy + sertifikat buatan sendiri | Hindari | Setiap PC harus mengimpor sertifikat secara manual |

Dasar opsi A: OpenRPA mengubah `ws://` menjadi `http://` saat memanggil server (`OpenRPA.Interfaces/global.cs:42-43`), dan launcher v2 menerima `ws://` maupun `wss://`. OpenCore hanya mendukung port 80 atau 443 untuk URL publiknya ([docs DockerCompose]), jadi HTTP memakai port 80.

### g. Lisensi

| Fitur | Gratis? | Dipakai di PoC? |
|---|---|---|
| Inti OpenCore (MPL-2.0): user/role, simpan workflow + versi, workitem queue, WebSocket OpenRPA, login lokal | **Gratis** ([Licensing & Support](https://docs.openiap.io/docs/architecture/Licensing%20&%20Support.html)) | Ya |
| Login SAML/WS-Fed, OAuth, OIDC (ADFS, Azure AD, Google) | Gratis menurut kode (di `src/LoginProvider.ts`, bukan `src/ee`); docs tidak menyebut lisensi ([Sign in Providers](https://docs.openiap.io/docs/flow/FederationProviders.html)) | Tidak |
| LDAP langsung | Tidak tersedia | — |
| OpenAPI endpoint, Grafana API, Git server | **Berbayar** ("Requires a valid license", [Configuration Values]) | Tidak |
| Modul `src/ee`: Forms, Workspaces, Resources/Billing, FaaS, OpenAPI proxy | **Berbayar** ([EE LICENSE](https://github.com/openiap/opencore/blob/master/src/ee/LICENSE)) | Tidak |
| Stack premium Grafana/OpenTelemetry | **Berbayar** ([DockerCompose]) | Tidak |
| Multi-tenancy | Status lisensi **belum diverifikasi** (docs mengaitkan dengan "purchase of extra services") | Tidak |
| OpenRPA client | Gratis (open source) | Ya |

Server PoC: `/config` → `"validlicense": false`. **Tidak ada fitur berbayar yang dipakai.**
