# Prompt: susun spesifikasi tech dan server dari PoC self-host

Tempel prompt di bawah ke sesi Claude Code yang memasang server `openrpa.adehilman.my.id`. Hasilnya dipakai untuk meminta server ke IT perusahaan.

---

```text
Server OpenCore di openrpa.adehilman.my.id sudah jalan dan sehat (UI menampilkan OpenCore 1.5.12.70).
Tugasmu sekarang BUKAN mengubah server, tapi mendokumentasikan apa saja yang dibutuhkan
supaya setup ini bisa direplikasi di server perusahaan.

## Aturan
- Hanya baca dan ukur. Jangan restart, upgrade, hapus, atau ubah container/konfigurasi yang sedang jalan.
  Kalau sebuah pengujian butuh perubahan, tanya saya dulu.
- Jangan tulis nilai rahasia (password, token, connection string berisi password) ke file mana pun.
  Tulis nama variabelnya saja, dan nilainya `<rahasia>`.
- Setiap angka harus hasil ukur atau dikutip dari dokumentasi resmi (sertakan link).
  Kalau tidak bisa dipastikan, tulis "belum diverifikasi" dan alasannya.

## Konteks server perusahaan (target replikasi)
- Akses lewat LAN/DNS internal, tanpa Cloudflare tunnel.
- Server sudah punya Node.js. Belum pasti Docker tersedia.
- Perusahaan punya database sendiri yang diakses lewat connection URL. Jenisnya belum pasti (mungkin bukan MongoDB).
- Client: OpenRPA 1.4.57 (MSI per-user, tanpa admin) di PC Windows, mode developer (attended)
  dan mode robot/agent (unattended, `isagent: true`).

## Yang harus dikumpulkan
1. Inventaris stack yang sedang jalan:
   - setiap service/container: image + tag + digest, fungsi, port internal, volume, restart policy;
   - `docker compose config` yang sudah disensor (secret jadi `<rahasia>`);
   - daftar nama environment variable per service, dan mana yang wajib.
2. Kebutuhan resource, hasil ukur:
   - `docker stats --no-stream` saat idle;
   - saat ada beban: login dari OpenRPA, buka/simpan workflow, jalankan 1 workflow lewat agent;
   - ukuran data MongoDB, ukuran volume, ukuran image total;
   - dari angka itu, rekomendasi untuk 10 dan 50 robot (tulis asumsinya).
3. Jawaban untuk keputusan IT. Masing-masing dengan bukti dari dokumentasi resmi atau uji:
   a. Apakah Docker wajib? Bisakah OpenCore jalan langsung di Node.js yang sudah ada (versi Node berapa)?
      Apa konsekuensinya untuk update dan dukungan?
   b. Database: apakah hanya MongoDB? Versi minimum? Wajib replica set? Hak akses apa yang dibutuhkan
      user database (readWrite saja, atau perlu buat index/collection/changeStream)?
      Bisakah pakai MongoDB eksternal lewat URL, dengan database khusus misalnya `openrpa_poc`?
   c. RabbitMQ: wajib atau opsional di versi ini? Apa yang hilang kalau tidak ada?
   d. Komponen lain (Node-RED, agent, grafana/otel, dsb.): mana yang wajib untuk Fase 1–3
      (developer publish, user menjalankan robot), mana yang bisa ditunda.
   e. Jaringan: port yang perlu dibuka dari PC client, path WebSocket yang dipakai OpenRPA,
      apakah HTTPS/sertifikat wajib atau opsional (uji `ws://` bila memungkinkan), dan apakah server bisa
      berjalan dan di-update sepenuhnya tanpa internet (operasional vs saat update).
   f. Lisensi: fitur apa yang gratis, dan apakah ada yang kita pakai yang butuh lisensi berbayar.
4. Kompatibilitas client:
   - uji OpenRPA 1.4.57 dengan `wsurl` ke server ini: login, simpan workflow, buka lagi,
     jalankan dari agent. Catat apa yang berhasil dan yang gagal (sertakan log atau pesan error).
   - Kalau saya yang harus menjalankan uji di PC Windows, tulis langkahnya dan tunggu hasil dari saya.
5. Operasional:
   - langkah backup dan restore yang sudah diuji, berapa lama, berapa besar hasilnya;
   - cara update versi dengan aman (pin tag, rollback);
   - akun dan role yang dibuat (admin, rpa-developers, rpa-users, akun robot).

## Output (di folder proyek ini)
- `TECH-STACK.md`: inventaris poin 1 dan jawaban poin 3, dalam bahasa Indonesia yang bisa dibaca
  atasan teknikal. Mulai dengan tabel ringkas "Wajib / Opsional / Tidak dipakai".
- `SPEC.md`: isi tabel di bawah ini dengan angka hasil ukur.
- `CLIENT.md`: setting yang perlu diubah di PC client (settings.json: wsurl, isagent, noweblogin),
  lokasi file, dan hasil uji poin 4.
- `IT-CHECKLIST.md`: daftar permintaan ke IT perusahaan yang bisa langsung dikirim
  (server, port, DNS, sertifikat, database, akun, izin PowerShell/DLL di PC client).

Template SPEC.md:

| Item | PoC (terukur) | Rekomendasi 10 robot | Rekomendasi 50 robot |
|---|---|---|---|
| OS |  |  |  |
| vCPU |  |  |  |
| RAM |  |  |  |
| Disk (data + backup) |  |  |  |
| Docker / Compose versi |  |  |  |
| OpenCore versi |  |  |  |
| MongoDB versi + replica set |  |  |  |
| RabbitMQ versi / tidak dipakai |  |  |  |
| Port masuk |  |  |  |
| Internet keluar |  |  |  |

Selesaikan dengan ringkasan singkat di chat: apa yang sudah pasti, apa yang belum diverifikasi,
dan pertanyaan yang perlu saya tanyakan ke IT.
```
