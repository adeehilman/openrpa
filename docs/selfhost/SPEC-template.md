# Spesifikasi server RPA (template untuk IT perusahaan)

Diisi dari hasil PoC di server rumah (`SPEC.md` dari sesi setup). Angka-angka di sini harus hasil ukur, bukan perkiraan.

## Ringkasan

| Item | Nilai |
|---|---|
| Fungsi | Orchestrator RPA (pengganti UiPath Orchestrator): simpan workflow, user/role, jadwal, antrean, log |
| Software | OpenFlow / OpenIAP OpenCore `<versi>`, MongoDB `<versi>`, RabbitMQ `<versi>` (Docker) |
| Lisensi | Inti MPL-2.0 (gratis). Modul berbayar yang dipakai: `<tidak ada / daftar>` |

## Server

| Item | PoC (terukur) | Rekomendasi 10 robot | Rekomendasi 50 robot |
|---|---|---|---|
| OS | `<…>` | Linux 64-bit + Docker Engine + Compose | sama |
| vCPU | `<…>` | `<…>` | `<…>` |
| RAM | `<…>` | `<…>` | `<…>` |
| Disk | `<…>` | `<…>` (+ ruang backup) | `<…>` |

## Jaringan

| Item | Nilai |
|---|---|
| Hostname | misalnya `rpa.perusahaan.local` (DNS internal) |
| Sertifikat | Opsional, disarankan: HTTPS dari CA internal, dipercaya PC Windows lewat GPO. Tanpa HTTPS: HTTP biasa di port 80 |
| Port masuk | 443 (HTTPS + WebSocket) atau 80 (HTTP) dari jaringan PC user/developer saja |
| Port keluar | `<kosong / registry image saat update>` |
| Internet | Tidak wajib. Operasional tanpa internet; update bisa lewat file image atau registry internal |

## PC client

| Item | Developer RPA | User |
|---|---|---|
| Aplikasi | OpenRPA (MSI per-user) + plugin | OpenRPA (MSI per-user) + launcher |
| Setting | `wsurl` → server internal | `wsurl` → server internal, `isagent: true` |
| Admin | Tidak perlu | Tidak perlu |
| Izin IT | DLL plugin, PowerShell launcher | sama |

## Operasional

| Item | Nilai |
|---|---|
| Backup | mongodump harian, simpan `<n>` hari, uji restore per `<periode>` |
| Update | Pin versi; update via `docker compose pull` setelah diuji di staging |
| Akun | Admin, role `rpa-developers`, `rpa-users`, akun robot unattended |
| Monitoring | `<…>` |
