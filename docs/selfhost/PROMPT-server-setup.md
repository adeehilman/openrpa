# Prompt: setup server OpenFlow self-host (untuk Claude Code di server rumah)

Cara pakai: buka Claude Code di server rumah (yang ada Docker-nya), di folder kosong misalnya `~/openflow-poc`. Lalu copy-paste seluruh isi blok di bawah sebagai pesan pertama.

> Prompt ini untuk agent yang punya akses nyata ke sistem. Sebelum menempel, cek dulu scope folder, larangan, dan kondisi berhenti di dalamnya.

```text
## Konteks
Saya sedang membuat PoC pengganti UiPath memakai OpenRPA (client Windows, versi 1.4.57) + OpenFlow
(sekarang bernama OpenIAP OpenCore) sebagai server/orchestrator. Saat ini client OpenRPA saya terhubung
ke cloud wss://app.openiap.io/. Tujuan sesi ini: menjalankan OpenFlow SELF-HOST di server ini (Docker),
supaya OpenRPA bisa terhubung ke server sendiri dan tidak butuh app.openiap.io.

Hal yang sudah pasti dari kode OpenRPA:
- Client memilih server lewat key "wsurl" di settings.json (default "wss://app.openiap.io/").
- Client berbicara dengan server lewat WebSocket (wss://<domain>/).
- "isagent": true di settings.json membuat OpenRPA tampil sebagai robot untuk user (daftar workflow + Play).

Akses publik akan lewat Cloudflare Tunnel ke hostname rpa.<DOMAIN_SAYA>. Tunnel-nya saya buat SENDIRI di
sesi lain. JANGAN membuat atau mengubah konfigurasi cloudflared. Tunnel akan mengarah ke satu port HTTP
lokal yang kamu tentukan dan laporkan, mis. http://localhost:<PORT>. TLS diterminasi oleh Cloudflare.

## Tugas
1. Riset dulu, sebelum menulis apa pun:
   - Baca dokumentasi resmi docker compose OpenFlow/OpenCore (docs.openiap.io, bagian Docker Compose)
     dan repo resmi github.com/openiap (opencore / docker compose contoh).
   - Tentukan versi image OpenFlow yang kompatibel dengan client OpenRPA 1.4.57. Cek versi yang
     dipakai app.openiap.io bila terlihat, lalu pin tag image (jangan pakai :latest tanpa dicatat).
   - Catat fitur apa saja yang butuh lisensi berbayar saat self-host (mis. LDAP/AD/SSO, modul lain).
   Tulis ringkasan temuan ke RESEARCH.md beserta URL sumber yang benar-benar kamu buka.
   Jika dokumentasi tidak bisa diakses, tulis [tidak terverifikasi] di klaim terkait. Jangan menebak.
2. Buat stack di folder ini saja:
   - docker-compose.yml berdasarkan contoh resmi: OpenFlow, MongoDB (replica set jika diwajibkan),
     RabbitMQ, dan komponen lain yang diwajibkan dokumen resmi. Reverse proxy/Traefik hanya jika
     dibutuhkan, karena TLS sudah di Cloudflare. Expose SATU port HTTP untuk tunnel.
   - .env (rahasia asli, chmod 600, masuk .gitignore) dan .env.example (tanpa rahasia).
   - Domain publik dikonfigurasi sebagai rpa.<DOMAIN_SAYA> dengan protokol https/wss
     (agar URL yang dibuat OpenFlow benar walau di belakang tunnel).
   - Volume persisten untuk MongoDB dan data OpenFlow.
3. Jalankan stack dan verifikasi lokal:
   - Semua container healthy. Web UI OpenFlow merespons di http://localhost:<PORT>.
   - Endpoint WebSocket merespons (uji dengan curl upgrade header atau tool sejenis).
   - Buat akun admin pertama sesuai cara resmi.
4. Siapkan akun dan role untuk PoC (via web UI/API resmi, catat langkahnya):
   - role "rpa-developers" dan "rpa-users"
   - user "dev1" (anggota rpa-developers) dan "user1" (anggota rpa-users)
5. Backup:
   - Skrip backup.sh (mongodump ke folder ./backups dengan timestamp) dan restore.sh.
   - Uji sekali: backup, lalu restore ke database uji terpisah (bukan menimpa database utama).
6. Ukur kebutuhan sumber daya:
   - Catat `docker stats` saat idle dan saat ada 1 client OpenRPA terhubung (minta saya menghubungkan),
     ukuran image, dan ukuran disk volume.
7. Dokumentasi akhir:
   - RUNBOOK.md: start/stop, update versi, backup/restore, reset password admin, lokasi log, troubleshooting.
   - SPEC.md: kebutuhan server untuk direplikasi di perusahaan, dari hasil ukur (CPU, RAM, disk,
     port, DNS/sertifikat, akun, backup, fitur berbayar yang relevan), plus perkiraan untuk 10 dan 50 robot
     dengan asumsi yang ditulis jelas.
   - CLIENT.md: isi settings.json untuk client:
       developer: {"wsurl":"wss://rpa.<DOMAIN_SAYA>/"}
       user:      {"wsurl":"wss://rpa.<DOMAIN_SAYA>/","isagent":true}
     serta langkah uji koneksi dari OpenRPA.

## Batasan
- Kerja HANYA di folder ini. Jangan ubah konfigurasi sistem di luar folder ini, kecuali menjalankan docker.
- JANGAN menyentuh container, volume, network, atau compose project lain yang sudah ada di server ini.
  Sebelum mulai, jalankan `docker ps` dan laporkan apa yang sudah berjalan serta port yang terpakai,
  lalu pilih port yang tidak bentrok.
- JANGAN membuat/mengubah cloudflared, firewall, router, atau DNS.
- JANGAN membuka port ke internet. Bind port hanya ke 127.0.0.1 (tunnel jalan di mesin ini). Jika tunnel
  saya ternyata di mesin lain, tanyakan dulu sebelum bind ke 0.0.0.0.
- Jangan menaruh rahasia di file yang bukan .env, dan jangan menampilkan isinya di output.
- Jangan memakai fitur berbayar atau trial tanpa bertanya.

## Berhenti dan tanya saya sebelum:
- menghapus container/volume/data apa pun
- memakai port yang sudah dipakai
- menjalankan perintah dengan sudo
- memilih versi OpenFlow yang berbeda dari temuan riset

## Selesai jika
- `docker compose ps`: semua service running/healthy setelah `docker compose down && docker compose up -d`.
- Web UI login admin berhasil di http://localhost:<PORT>.
- Uji backup + restore berhasil.
- RESEARCH.md, RUNBOOK.md, SPEC.md, CLIENT.md, docker-compose.yml, .env.example ada dan lengkap.
- Laporan akhir berisi: PORT untuk tunnel, versi yang di-pin, akun yang dibuat (tanpa password),
  hal yang [tidak terverifikasi], dan langkah yang harus saya lakukan berikutnya (tunnel + uji client).

Setelah tiap langkah besar, tulis: ✅ <apa yang selesai> dan lanjut ke langkah berikutnya.
```

Setelah sesi itu selesai, langkah lanjutan yang kamu lakukan sendiri:

1. Buat Cloudflare Tunnel `rpa.<domain>` → `http://localhost:<PORT>` sesuai laporan sesi tadi. Pastikan WebSocket tidak dimatikan.
2. Buka `https://rpa.<domain>` di browser dan login sebagai admin.
3. Uji client (Fase 2 di `PLAN.md`): tutup OpenRPA, ubah `wsurl`, buka OpenRPA, lalu cek status bar.
4. Kirim ke saya: `SPEC.md`, `CLIENT.md`, dan screenshot status bar OpenRPA yang terhubung ke server sendiri. Setelah itu saya buatkan Launcher v2 (Fase 3).
