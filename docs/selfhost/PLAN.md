# Plan: OpenRPA self-host (tanpa app.openiap.io)

Tujuan: membuktikan OpenRPA bisa dipakai sebagai **produk jadi**, bukan hanya untuk development.

- **Server**: OpenFlow (OpenIAP OpenCore) berjalan di server sendiri, menggantikan `app.openiap.io`.
- **Developer RPA**: membuat workflow di OpenRPA, lalu menyimpannya (publish) ke server sendiri.
- **User**: di PC mereka cukup klik satu shortcut "Robot RPA", login ke server sendiri, pilih proses, klik Play. Robot juga bisa jalan terjadwal.

PoC dijalankan di **server rumah** (Docker + Cloudflare Tunnel). Kalau berhasil, hasilnya berupa **spesifikasi** yang tinggal direplikasi di server perusahaan.

## Arsitektur target

```
                   Jaringan kantor (internet tidak wajib)
                              │  WebSocket: wss (HTTPS, disarankan) atau ws (HTTP)
                              ▼
               Cloudflare Tunnel  ──  rpa.<domain>  (disiapkan terpisah)
                              │  HTTP ke container
┌──────────────── Server rumah (Docker) ─────────────────────────┐
│  OpenFlow / OpenCore   (web UI + API + websocket untuk OpenRPA) │
│  MongoDB (replica set) (workflow, user, log, workitem)          │
│  RabbitMQ              (antrean pesan robot ↔ server)           │
│  Node-RED / agent      (jadwal & trigger, fase 4)               │
└────────────────────────────────────────────────────────────────┘
          ▲ save/publish                    ▲ unduh workflow, kirim log
          │                                 │
   PC Developer RPA                     PC User
   OpenRPA (designer)                   Launcher → OpenRPA mode agent
   wsurl = wss://rpa.<domain>/          wsurl = wss://rpa.<domain>/, isagent = true
```

Padanan dengan UiPath:

| UiPath | Self-host kita |
|---|---|
| Orchestrator | OpenFlow di server sendiri |
| Studio → Publish | OpenRPA designer → Save (versi tersimpan di OpenFlow) |
| Folder / role | Permission per workflow ke role, misalnya `rpa-users` |
| UiPath Assistant | OpenRPA dengan `"isagent": true` (AgentWindow: daftar workflow + Play/Stop) |
| Triggers | Node-RED (cron/HTTP) → jalankan workflow di robot |
| Queues | Workitem Queue OpenFlow |
| Auto-update Assistant | Launcher (sudah terbukti untuk plugin) |

## Fakta dari kode OpenRPA yang jadi dasar plan

| Fakta | Lokasi kode |
|---|---|
| Alamat server dibaca dari `wsurl` di `settings.json`, default `wss://app.openiap.io/` | `OpenRPA.Interfaces/Config.cs:18` |
| `settings.json` ada di `Documents\OpenRPA`, atau `%APPDATA%\OpenRPA` kalau file itu ada di sana | `OpenRPA.Interfaces/Extensions.cs:328` |
| `"isagent": true` membuat OpenRPA membuka AgentWindow, bukan designer | `OpenRPA/App.xaml.cs:207` |
| Ada `noweblogin`, `username` di config (opsi login tanpa browser) | `OpenRPA.Interfaces/Config.cs` |

## Fase dan kriteria lulus

### Fase 1. Server OpenFlow self-host (sesi terpisah, pakai `PROMPT-server-setup.md`)

- Stack OpenFlow resmi berjalan di Docker server rumah, versi di-pin.
- Admin bisa login ke web UI lewat `https://rpa.<domain>` (setelah tunnel jadi).
- Dibuat role `rpa-developers` dan `rpa-users`, satu akun developer, dan satu akun user uji.
- Backup MongoDB bisa dijalankan dan di-restore sekali sebagai uji.

**Lulus jika:** `wss://rpa.<domain>/` menerima koneksi OpenRPA (status bar OpenRPA menampilkan `Connected to wss://rpa.<domain>/`).

### Fase 2. Developer publish ke server sendiri

- Di PC developer, ubah `wsurl` di `settings.json` ke `wss://rpa.<domain>/` (tutup OpenRPA dulu), lalu login dengan akun developer.
- Simpan satu workflow demo, misalnya Message Box dari OpenRPA.UIKit atau RPA Challenge WebView.
- Di web OpenFlow, beri permission workflow itu ke role `rpa-users`.

**Lulus jika:** workflow terlihat di web OpenFlow lengkap dengan versinya, dan perubahan berikutnya menambah versi baru.

### Fase 3. PC user: shortcut "Robot RPA" (produk jadi)

Launcher v2 (`tools/launcher`) akan ditambah:

1. **Profil server**: kalau `settings.json` belum ada, tulis `{"wsurl":"wss://rpa.<domain>/","isagent":true}`. Kalau sudah ada, ubah hanya dua key itu tanpa menghapus key lain.
2. **Update plugin** dari sumber yang bisa dikonfigurasi: GitHub Releases (sekarang), atau URL/folder share internal (untuk perusahaan, supaya PC user tidak perlu internet).
3. Jalankan OpenRPA dalam mode agent.

**Lulus jika** di PC user (akun Windows biasa, tanpa admin):
- Klik shortcut, lalu login ke server sendiri.
- Workflow dari developer muncul di daftar, Play berhasil jalan, dan log-nya terlihat di web OpenFlow.
- Selama proses ini **tidak ada koneksi ke app.openiap.io**. Diverifikasi dengan memblokir domain itu di file hosts PC uji, atau dengan melihat status bar.

### Fase 4. Unattended (setelah fase 1–3 lulus)

- Jadwal dari Node-RED, misalnya setiap hari jam 08.00, menjalankan workflow di robot tertentu.
- Workitem Queue untuk data per transaksi.
- Robot tanpa orang dengan RDService (auto-login sesi Windows). Ini butuh akun robot khusus dan izin IT.

### Fase 5. Spesifikasi untuk server perusahaan

Dari hasil PoC, isi `SPEC-template.md`: kebutuhan server yang diukur (bukan tebakan), port, DNS/sertifikat, backup, update, akun, dan daftar yang perlu disetujui IT.

## Pembagian kerja

| Bagian | Siapa | Di mana |
|---|---|---|
| Cloudflare Tunnel `rpa.<domain>` → container OpenFlow | Kamu | Server rumah (sesi terpisah) |
| Stack OpenFlow + runbook + spesifikasi terukur | Sesi Claude di server rumah, pakai `PROMPT-server-setup.md` | Server rumah |
| Launcher v2 (profil server, mode agent, sumber update internal) | Claude di repo ini | `tools/launcher` |
| Uji fase 2–3 dari PC | Kamu | PC kantor/rumah |

## Risiko dan hal yang harus dicek

| Risiko | Cara cek / mitigasi |
|---|---|
| Versi OpenFlow tidak cocok dengan client OpenRPA 1.4.57 | OpenRPA kamu saat ini terhubung ke app.openiap.io. Pakai versi OpenFlow yang sama dengan yang dipakai app.openiap.io (lihat versi di web UI-nya), lalu pin tag image-nya |
| Fitur berbayar (misalnya login AD/LDAP/SSO) | Sesi server mencatat fitur apa yang butuh lisensi, berdasarkan dokumentasi resmi |
| WebSocket lewat Cloudflare Tunnel | Cloudflare mendukung WebSocket. Uji koneksi OpenRPA di fase 1 |
| Login lewat browser (web login) ke domain sendiri | Uji di fase 2. Alternatifnya `noweblogin` + username/password |
| Data di server rumah | Hanya data demo, tanpa data perusahaan |
| PC kantor tidak bisa akses domain rumah | Uji fase 3 bisa di PC pribadi dulu. Untuk perusahaan nanti, server dan DNS internal |
