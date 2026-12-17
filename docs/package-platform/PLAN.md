# Plan: RPA Package Platform (tiruan Manage Packages + Orchestrator Libraries UiPath)

Tujuan: developer RPA membuat activity sendiri dengan bantuan AI **tanpa membuka kode OpenRPA dan tanpa memasang tool build di PC**, lalu activity itu sampai ke PC developer lain dan robot dengan aman, semuanya di server kantor (bisa tanpa internet).

## Alur

```
Chat AI (skill) ──► zip kode (.cs) ──► RPA Package Portal (web kantor)
                                        1. Upload zip
                                        2. Build otomatis (Linux, container) → log di layar
                                        3. Cek otomatis: build lolos, activity terbaca,
                                           tidak ada properti yang dihapus/diganti dari versi sebelumnya
                                        4. Download DLL untuk tes di OpenRPA sendiri
                                        5. Publish → server paket, set "pilot"
                                        6. Promote → set "stable"
                                                │
                       Server paket (BaGetter, NuGet feed)
                                                │
              ┌─────────────────────────────────┴──────────────────────────┐
     Developer: OpenRPA Package Manager                      Robot: launcher + task update
     (Install / Update / Rollback per PC)                    (ikut set pilot / stable)
```

Perbedaan dengan UiPath yang disengaja: OpenRPA memuat satu versi per paket per PC (bukan per proses). Karena itu versi diatur per kelompok robot (set), dan versi baru **boleh menambah, tidak boleh menghapus atau mengganti nama** properti. Aturan itu dicek otomatis oleh portal.

## Keputusan teknis

| Keputusan | Pilihan | Alasan |
|---|---|---|
| Format paket | NuGet `.nupkg` | Standar .NET, sama seperti UiPath |
| Server paket | BaGetter (container) | Open source, ringan, satu server dengan OpenCore |
| Tempat build | Linux (container), `dotnet build` | Tanpa VM Windows. Syarat: paket tim **tanpa file .xaml** |
| Tampilan designer paket tim | **AutoDesigner** dari UIKit | Dibuat otomatis dari properti activity, jadi AI cukup menulis `.cs` |
| Referensi OpenRPA | **Activity SDK** (DLL referensi OpenRPA 1.4.57.13 + UIKit) | Developer/AI tidak perlu kode OpenRPA |
| AI | Skill / Project claude.ai "OpenRPA Activity Builder" | Output selalu zip sesuai format portal |

## Tahapan

| # | Tahap | Isi | Selesai jika |
|---|---|---|---|
| 1 | **Activity SDK + AutoDesigner** | AutoDesigner di UIKit; `OpenRPA.ActivitySDK.zip` (DLL referensi, template proyek, contoh); CI membuild paket contoh **di Linux** | Paket contoh (HTTP Request) jadi `.nupkg` di runner Ubuntu dan activity-nya muncul dengan AutoDesigner di OpenRPA |
| 2 | **Server paket** | Container BaGetter di compose server, API key, backup | Paket contoh bisa di-push dan tampil di web |
| 3 | **Portal** | Upload zip, build terisolasi, cek otomatis, download, publish, promote, rollback, login | Zip dari AI → paket di server paket tanpa tool di PC |
| 4 | **Skill AI** | Aturan, API ringkas, contoh, format zip, aturan versi | "Buat activity HTTP Request" → zip lolos portal di percobaan pertama |
| 5 | **Package Manager** (PC) | Daftar paket, Install/Update/Rollback, pasang file lokal untuk tes | Install → update → rollback berhasil di PC uji |
| 6 | **Set robot** | Paket set `Company.RPA.Pilot` / `Company.RPA.Stable`; launcher memasang isi set | Mengubah set memindahkan versi di robot pilot tanpa disentuh |
| 7 | **UIKit lewat jalur yang sama** | UIKit dipublish sebagai `.nupkg` ke server paket | Tidak ada lagi distribusi plugin lewat GitHub Release |
| 8 | **Uji coba tim** | Kevin membuat HTTP Request dari chat AI sampai robot pilot | Tanpa membuka kode OpenRPA dan tanpa tool di PC |

## Keamanan portal

- Hanya file `.cs` (dan `README.md`) yang diambil dari zip. File proyek, target MSBuild, dan skrip di dalam zip diabaikan; portal memakai `.csproj` miliknya sendiri.
- Build di container sekali pakai tanpa jaringan (paket NuGet referensi sudah ada di image).
- Login wajib. Stable hanya dari versi yang sudah di pilot.

## Status

- [x] 1. Activity SDK + AutoDesigner: `tools/activity-sdk`, AutoDesigner di UIKit. Build paket contoh di Linux terbukti (lokal dengan DLL stub; CI dengan DLL asli di runner Ubuntu). Tampilan di OpenRPA belum diuji
- [x] 2. Server paket: BaGetter di `tools/package-portal/docker-compose.yml`
- [x] 3. Portal: upload, build, cek (activity + kompatibilitas), unduh, publish, login. Smoke test end-to-end lolos (lokal; CI menjalankannya juga). Promote/rollback menunggu tahap 6
- [x] 4. Skill AI: `tools/activity-sdk/skill/openrpa-activity-builder` (+ zip di release), contoh `Company.Activities.Samples` (UIKit target + SAP) ikut dibuild CI. Panduan developer: `PANDUAN-DEVELOPER.md`. Belum dicoba di claude.ai
- [x] 5. Package Manager: `tools/platform-msi/PackageManager.ps1` (Start Menu), modul bersama `tools/launcher/RpaPackages.psm1` (install, pin, uninstall, sync set). Tampilan WinForms belum dicoba di Windows; fungsi modulnya diuji di CI
- [x] 6. Set robot: `RPA.Set.Pilot` / `RPA.Set.Stable` (metapackage), halaman **Set robot** di portal (masuk pilot, promote, rollback, keluarkan). Launcher/task memasang isi set bila `PACKAGEFEED` diisi; MSI punya properti `PACKAGEFEED`, `CHANNEL`
- [x] 7. UIKit lewat jalur yang sama: CI membuat `OpenRPA.UIKit.<versi>.nupkg`, diimpor lewat portal (**Import paket jadi**)
- Smoke test CI (23 pemeriksaan): build, kompatibilitas, publish, import UIKit, pilot, promote, PC sync (naik, turun, hapus, pin, unpin), rollback
- [ ] 8. Uji coba tim
