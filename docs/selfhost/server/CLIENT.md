# CLIENT: setting OpenRPA 1.4.57 di PC Windows

Server PoC: `openrpa.adehilman.my.id`. Di perusahaan, ganti dengan nama DNS internal, mis. `rpa.perusahaan.local`.
Semua key di bawah dibaca dari kode OpenRPA di repo ini (`OpenRPA.Interfaces/Config.cs`).

## 1. Lokasi `settings.json`

OpenRPA memilih folder ini (urutan dari `OpenRPA.Interfaces/Extensions.cs:336–344`):
1. `%APPDATA%\OpenRPA\settings.json`, jika file itu ada; selain itu
2. `%USERPROFILE%\Documents\OpenRPA\settings.json`.

Di folder yang sama ada `logfile.txt` (jika `"log_to_file": true`), workflow lokal, dan cache.
**Tutup OpenRPA dulu (termasuk ikon tray) sebelum mengedit.** OpenRPA menulis ulang file ini saat keluar.

## 2. Setting yang diubah

Ubah hanya key berikut; key lain biarkan.

| Key | Tipe / default | Developer (attended) | Robot / user (agent) | Fungsi |
|---|---|---|---|---|
| `wsurl` | string, default `wss://app.openiap.io/` | `wss://openrpa.adehilman.my.id/` | sama | Alamat server (WebSocket, path `/`) |
| `isagent` | bool, default `false` | `false` / tidak diisi | `true` | `true` = buka AgentWindow (daftar workflow + Play), bukan designer (`OpenRPA/App.xaml.cs:207`) |
| `noweblogin` | bool, default `false` | `false` | `true` untuk unattended | `true` = tidak membuka browser untuk login; pakai `username` + password |
| `username` | string | (diisi otomatis) | akun robot | Dipakai bersama `noweblogin` |
| `unsafepassword` | string | — | password akun robot (sekali) | Saat start, dienkripsi ke key `password` (DPAPI, per user Windows) lalu dikosongkan (`RobotInstance.cs:1163–1180`) |
| `jwt`, `password` | byte[] terenkripsi | hapus saat pindah server | hapus saat pindah server | Token/password dari server lama |
| `log_to_file` | bool, default `false` | `true` saat uji | `true` saat uji | Tulis `logfile.txt` |

Developer:
```json
{
  "wsurl": "wss://openrpa.adehilman.my.id/",
  "log_to_file": true
}
```

Robot unattended (agent):
```json
{
  "wsurl": "wss://openrpa.adehilman.my.id/",
  "isagent": true,
  "noweblogin": true,
  "username": "<akun robot>",
  "unsafepassword": "<rahasia>",
  "log_to_file": true
}
```

Robot attended (user klik Play sendiri, login lewat browser): seperti di atas tanpa `noweblogin`, `username`, `unsafepassword`.

## 3. Yang dibutuhkan PC client

| Item | Nilai |
|---|---|
| Koneksi | TCP 443 ke server (HTTPS + WebSocket), atau TCP 80 bila server memakai HTTP biasa (`wsurl` = `ws://…`). Endpoint yang dipakai: `/config`, `/AddTokenRequest`, `/Login?key=…` (browser), `/GetTokenRequest?key=…`, WebSocket `/` |
| Sertifikat | Hanya bila memakai `wss://`: harus dipercaya Windows (CA internal via GPO). OpenRPA (.NET) memakai trust store Windows. Dengan `ws://` tidak perlu sertifikat |
| Proxy kantor | Bila ada proxy/SSL inspection: host server harus di-bypass, atau proxy harus mengizinkan WebSocket |
| Browser | Untuk web login (default). Tidak perlu jika `noweblogin: true` |
| Admin Windows | Tidak perlu (MSI per-user) |

## 4. Hasil uji kompatibilitas

Status: **uji client ditunda** (perlu PC Windows). Yang sudah terverifikasi dari sisi server:

| Uji | Hasil | Bukti |
|---|---|---|
| WebSocket di `wss://openrpa.adehilman.my.id/` | ✅ `101 Switching Protocols` | curl dari server lewat Cloudflare |
| `/config` lewat domain publik | ✅ `wsurl: wss://openrpa.adehilman.my.id/`, `version: 1.5.12.70` | curl |
| Web UI login admin | ✅ (dilaporkan user: UI menampilkan OpenCore 1.5.12.70) | |
| Simpan workflow + versi lewat API (tanpa OpenRPA) | ✅ koleksi `openrpa`, history 2 versi | Uji terisolasi, TECH-STACK §2b |
| OpenRPA: koneksi + login | ⏳ belum diuji | |
| OpenRPA: simpan workflow, buka lagi | ⏳ belum diuji | |
| OpenRPA agent: workflow muncul + Play | ⏳ belum diuji | |
| Unattended (`noweblogin`) | ⏳ belum diuji | |

Kompatibilitas protokol menurut docs: OpenCore 1.5 tetap mendukung protokol WebSocket lama "to keep supporting older versions of OpenRPA and NodeRED" ([OpenIAP network protocol](https://docs.openiap.io/docs/flow/ProtocolDetails.html)). app.openiap.io (yang selama ini dipakai OpenRPA 1.4.57 kamu) menjalankan versi server yang sama, 1.5.12.70.

## 5. Langkah uji (dijalankan di PC Windows, kirim hasilnya)

Sebelum mulai, kabari saya agar server merekam `docker stats` + log selama uji (perintah di server: `tools/measure.sh client-test 24`, ±2 menit per tahap).

**A. Developer (akun `dev1`)**
1. Tutup OpenRPA. Edit `settings.json` (§1) → isi blok "Developer" (§2). Hapus `jwt`, `username`, `password` jika ada. Simpan.
2. Jalankan OpenRPA. Browser terbuka ke `https://openrpa.adehilman.my.id/Login?key=…` → login `dev1`.
3. ✅ jika status bar: `Connected to wss://openrpa.adehilman.my.id/ as dev1`. 📷 screenshot status bar.
4. Buat project `PoC` + workflow `HelloPoC` (1 aktivitas Message Box / Write Line). Save.
5. Ubah teks aktivitasnya, Save lagi (harus jadi versi ke-2).
6. Tutup OpenRPA, buka lagi → workflow `HelloPoC` masih ada dan isinya versi terakhir.
7. Di web `https://openrpa.adehilman.my.id` (login `rpaadmin`): cari workflow `HelloPoC`, beri permission **Read + Invoke** ke role `rpa-users`. Catat langkah/menu yang dipakai.

**B. Robot/agent (akun `user1`)**
8. Di PC/akun Windows lain (atau ganti `settings.json`): isi blok "Robot attended" (§2), login `user1`.
9. ✅ jika AgentWindow terbuka dan `HelloPoC` muncul di daftar. Klik Play → workflow jalan.
10. Di web: buka entitas workflow/instance → cek ada catatan run (state completed).

**C. Unattended (opsional)**
11. Isi blok "Robot unattended" (§2) untuk `user1` (password ada di `.env` server, kirim lewat jalur aman). Jalankan OpenRPA → login tanpa browser.

**Yang dikirim balik untuk tiap langkah:** ✅/❌, screenshot status bar, dan bila gagal: pesan error + isi `logfile.txt` (folder §1) di sekitar waktu error.
Saya lengkapi §4 dan SPEC.md (beban) dari hasil itu.

## 6. Troubleshooting

| Gejala | Kemungkinan | Cek |
|---|---|---|
| Status bar diam di `Connecting to …` | DNS/port 443 atau 80/sertifikat/proxy | Buka `https://<server>/config` (atau `http://` untuk `ws://`) di browser PC yang sama |
| Browser login membuka domain lain | `domain` di server salah | `/config` → `wsurl` harus sama dengan `wsurl` di PC |
| Masih terhubung ke app.openiap.io | File `settings.json` yang diedit salah, atau OpenRPA masih jalan saat edit | §1; cek `OpenRPA.exe` di Task Manager |
| Agent: daftar workflow kosong | Workflow belum diberi permission ke role robot | Langkah A7 |
| Login web OK tapi OpenRPA tetap minta login | Polling `/GetTokenRequest` diblok proxy | Coba `noweblogin` + `username` + `unsafepassword` |
