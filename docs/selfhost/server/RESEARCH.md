# RESEARCH: OpenFlow / OpenIAP OpenCore self-host

Tanggal riset: 2026-12-09. Semua URL di bawah benar-benar dibuka di sesi ini (lewat `curl`).
Klaim tanpa sumber yang bisa dibuka ditandai **[tidak terverifikasi]**.

## 1. Sumber resmi yang dibaca

| Sumber | URL | Isi yang dipakai |
|---|---|---|
| Docs: Install using docker-compose | https://docs.openiap.io/docs/flow/DockerCompose.html | Cara resmi (repo `open-rpa/docker`, `normal-up.sh`), admin pertama, domain kustom, "only port 80 or 443 is supported" |
| Repo compose resmi | https://github.com/open-rpa/docker (`docker-compose.yml`, `db-backup.sh`, `db-restore.sh`, `normal-up.sh`) | Daftar service + env api |
| Docs: Configuration Values | https://docs.openiap.io/docs/flow/ConfigurationValues.html | `domain`, `protocol`, `port`, `aes_secret`, `cookie_secret`, `enable_analytics`, opsi berlisensi |
| Docs: Requirements | https://docs.openiap.io/docs/flow/Requirements.html | Ukuran RAM/disk resmi |
| Docs: Licensing & Support | https://docs.openiap.io/docs/architecture/Licensing%20&%20Support.html | MPL-2.0, model open-core, telemetri |
| Docs: Managing Roles | https://docs.openiap.io/docs/flow/Managing-Roles.html | Role bawaan, RPA role |
| Docs: Creating a New User | https://docs.openiap.io/docs/flow/Creating-a-New-User.html | Users → Add User |
| Docs: Manage Sign in Providers | https://docs.openiap.io/docs/flow/FederationProviders.html | Local, WS-Fed/SAML, OAuth, OIDC |
| Docs: Enable Multi-Tenancy | https://docs.openiap.io/docs/flow/Enable-Multi-Tenancy.html | Customer/tenant (tidak dipakai di PoC) |
| Source OpenCore | https://github.com/openiap/opencore (`src/Config.ts`, `src/WebServer.ts`, `src/LoginProvider.ts`, `src/DatabaseConnection.ts`, `src/Crypt.ts`, `src/ee/LICENSE`, `package.json`) | Cara `baseurl()` dibentuk, admin pertama, hash password, batas EE |
| Helm chart resmi | https://github.com/open-rpa/helm-charts (`charts/openflow/values.yaml`) | Versi komponen pembanding |
| Versi app.openiap.io | https://app.openiap.io/config | `"version":"1.5.12.70"` |
| Tag image | https://hub.docker.com/v2/repositories/openiap/openflow/tags | Tag yang tersedia |
| Isi image | `openiap/openflow:1.5.12.70` (`/app/package.json`, `node_modules/mongodb`, `node_modules/@openiap/nodeapi`) | Versi persis + driver |

Salinan mentah semua file di atas ada di `.research/` (tidak masuk git).

## 2. Versi yang di-pin

| Komponen | Tag | Digest (saat diuji) | Alasan |
|---|---|---|---|
| OpenFlow / OpenCore | `openiap/openflow:1.5.12.70` | `sha256:d85fcd66…9175f` | Sama persis dengan versi yang dijalankan app.openiap.io (`/config` → `1.5.12.70`), yang saat ini sudah dipakai client OpenRPA 1.4.57 kamu. Rilis Docker Hub 2026-12-02. |
| MongoDB | `mongo:7.0` (7.0.50) | `sha256:9cd8fe36…c20f` | Lihat catatan di bawah. |
| RabbitMQ | `rabbitmq:3.13` (3.13.7) | `sha256:87178a0e…c1e3` | File resmi memakai `rabbitmq` tanpa tag; helm resmi memakai 3.8.3-management (sudah lama EOL). 3.13 = seri 3.x terakhir; driver `amqplib 0.10.4` di image. 4.x **belum diuji**. |

Catatan penting:
- **`:latest` TIDAK sama dengan versi terbaru.** Di Docker Hub, `openiap/openflow:latest` = 1.5.12.62 (2025-10-28), sedangkan 1.5.12.70 hanya ada sebagai tag bernomor dan `edge`. Selalu pin tag bernomor.
- Repo GitHub `openiap/opencore` (master, `package.json` 1.5.11.124) **lebih tua** dari image. Isi image dicek langsung: `/app/package.json` = 1.5.12.70, driver `mongodb` 4.11.0.
- **MongoDB 6.0 vs 7.0.** Driver Node 4.11 secara resmi didukung sampai MongoDB 6.0, jadi stack pertama kali dijalankan dengan `mongo:6.0`. Hasilnya: housekeeping OpenFlow langsung error
  `Cannot perform an update or delete on a time-series collection when querying on a field that is not the metaField 'userid'`
  (koleksi `dbusage`/`audit` adalah time-series; MongoDB 6.0 membatasi delete di time-series, 7.0 tidak). Setelah upgrade in-place ke 7.0 (FCV 7.0), error hilang dan seluruh uji (login, API, websocket, backup/restore) lulus. Kombinasi driver 4.11 + server 7.0 tidak tercantum di tabel kompatibilitas MongoDB **[tidak terverifikasi secara resmi, terbukti jalan di uji ini]**. File compose resmi memakai `mongo` tanpa tag (= 8.x saat ini) **[8.x tidak diuji]**.
- CPU harus mendukung AVX untuk MongoDB ≥ 5 (docs resmi, bagian Troubleshooting). Server PoC: i7-7600U, AVX ada.

## 3. Kompatibilitas dengan OpenRPA 1.4.57

- OpenRPA berbicara lewat WebSocket ke `wss://<domain>/` (path `/`). OpenCore 1.5 masih melayani protokol lama ini: setting `websocket_package_size` dkk. di Configuration Values diberi keterangan "OpenCore version 1 settings, only relevant for old angularjs webinterface and **OpenRPA clients**".
- Uji lokal: `GET /` dengan header Upgrade → `101 Switching Protocols` (begitu juga `/ws/v2` untuk client baru).
- `/config` di server ini mengembalikan `wsurl: wss://rpa.example.com/` (dari `domain` + `protocol=https`).
- Koneksi client OpenRPA nyata ke server ini **belum diuji** (menunggu tunnel + domain).

## 4. Keputusan desain (berbeda dari file resmi) dan alasannya

| File resmi | Di PoC | Alasan |
|---|---|---|
| Traefik di port 80 (routing berdasar hostname) | Tanpa Traefik; `127.0.0.1:8480 → api:3000` | TLS + hostname ditangani Cloudflare Tunnel. Port 80 di server ini sudah dipakai proses lain. |
| `domain=localhost.openiap.io`, `protocol` default `http` | `domain=${PUBLIC_DOMAIN}`, `protocol=https`, `port=3000` | Di `Config.ts`, `baseurl()` = `protocol://domain` dan **port 80/443/3000 tidak ditulis di URL**, jadi URL publik menjadi `https://rpa.<domain>/` dan `wss://rpa.<domain>/` walau container mendengar di 3000. Docs "only port 80 or 443 is supported" berlaku untuk URL publik, dan itu 443 (Cloudflare). |
| `aes_secret` nilai contoh di file | Acak 32-byte dari `.env` | Nilai contoh publik = password user bisa didekripsi siapa pun. `cookie_secret` default juga hardcoded di source (`Config.ts`), jadi ikut diganti, beserta `oidc_cookie_key`. |
| api: `--inspect=0.0.0.0:5858`, port 5858 di-publish | `command: ["index.js"]`, 5858 tidak di-publish | Default image menjalankan Node debugger tanpa autentikasi = remote code execution. |
| api mount `/var/run/docker.sock` | Tidak di-mount | Hanya diperlukan agar OpenCore bisa menjalankan agent/Node-RED sebagai container (fase 4). Mount socket = akses root ke host. Akan ditambahkan + Traefik saat fase 4. |
| `mongosetup` (harus `up` dua kali) | Healthcheck mongodb meng-initiate replica set | Satu kali `up` sudah lengkap; `api` menunggu mongodb PRIMARY. |
| RabbitMQ `guest/guest`, tanpa volume | User/password dari `.env`, volume `rabbitmq_data`, hostname tetap | Kredensial bukan default; antrean persisten melewati restart. |
| `enable_analytics` default `true` | `false` | Docs Licensing: OpenCore mengirim statistik anonim ke OpenIAP; dimatikan untuk PoC (bisa dinyalakan di `.env`). |
| MongoDB tanpa autentikasi | Sama (tidak di-publish ke host, hanya network internal) | Mengikuti file resmi. Untuk perusahaan: aktifkan auth + keyFile (lihat SPEC.md). |

## 5. Admin pertama (cara resmi)

Docs: "The first username and password you try to login as, will be created and made admin. This cannot be admin, root or other common administrate account names."
Source `LoginProvider.ts`: selama belum ada login provider di DB, login lokal pertama ke `/local` membuat user tsb + memasukkannya ke role `admins`, lalu menyimpan provider "Local". Login berikutnya divalidasi biasa.
Admin PoC: `rpaadmin` (dibuat lewat form login lokal → `POST /local`).

## 6. Fitur berbayar saat self-host

Model: open-core. Inti MPL-2.0; fitur "enterprise" butuh `license_key` + langganan OpenIAP.

| Fitur | Status | Sumber |
|---|---|---|
| OpenFlow inti: user/role, simpan workflow OpenRPA + versi/history, workitem queue, websocket untuk OpenRPA, login Local | **Gratis (MPL-2.0)** | Licensing docs; source di luar `src/ee` |
| Login federasi: WS-Federation/SAML (Office365, ADFS), OAuth 2.0 (Azure AD, Google), OpenID Connect | **Gratis** (kode di `src/LoginProvider.ts`, bukan `src/ee`) | FederationProviders docs + source. Tidak ada keterangan lisensi di docs **[status lisensi tidak dinyatakan eksplisit]** |
| LDAP / Active Directory langsung (bind LDAP) | **Tidak ada** di daftar provider. AD on-prem lewat ADFS (SAML/WS-Fed) | FederationProviders docs (hanya 3 jenis) |
| OpenAPI endpoint (`enable_openapi`) | **Butuh lisensi** | Configuration Values: "Requires a valid license" |
| Grafana data source API (`enable_grafanaapi`) | **Butuh lisensi** | Configuration Values |
| Git server `/git` (`enable_gitserver`) | **Butuh lisensi** | Configuration Values |
| Modul `src/ee/*`: Forms (FormIO), Workspaces, Resources/Billing/Payments (Stripe), FaaS, OpenAPI proxy | **Butuh lisensi** (EE License: hanya boleh dipakai produksi dengan langganan) | `src/ee/LICENSE` |
| Premium compose (`docker-compose-ee.yml`): Grafana + OpenTelemetry stack | **Butuh lisensi** ("cannot run with other domains, without a valid license") | DockerCompose docs |
| Multi-tenancy (customer) | Ada setting `multi_tenant`; halaman docs mengaitkannya dengan "purchase of extra services" **[status lisensi tidak terverifikasi]** | Enable-Multi-Tenancy docs |

Server PoC: `/config` → `"validlicense": false`. Tidak ada fitur berbayar/trial yang dipakai.

## 7. Kebutuhan sumber daya menurut docs resmi (Requirements)

Tanpa premium: RabbitMQ 200–300 MB, tiap api node 200–300 MB, Traefik 100–200 MB, tiap Node-RED 120–250 MB, MongoDB "sebanyak mungkin, minimal 200 MB"; minimum total 1 GB RAM; tiap image 0.5–1 GB; alokasikan minimal 10 GB disk. Hasil ukur PoC ada di SPEC.md.

## 8. Belum diverifikasi / terbuka

- Koneksi client OpenRPA 1.4.57 ke server ini (perlu tunnel + domain).
- Login web lewat browser dari OpenRPA ke domain sendiri (bandingkan `noweblogin`).
- Pemakaian sumber daya saat client terhubung.
- MongoDB 7.0 + driver 4.11 tidak ada di tabel resmi (terbukti jalan di uji).
- Status lisensi login federasi dan multi-tenancy tidak dinyatakan eksplisit di docs.
