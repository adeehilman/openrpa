# Mulai di sini

Semua pekerjaan ada di branch **`master`**. Branch lain (`claude/relaxed-lamport-0s1fce`,
`rebuild-openrpa`, `claude/wonderful-cerf-a6i18x`) sudah digabung ke sini dan tidak perlu dipakai lagi.

## Isi repo

| Folder | Isi |
|---|---|
| `OpenRPA/`, `OpenRPA.*/` | Kode OpenRPA (open source), termasuk perbaikan tray: klik kanan → Exit, jendela selalu muncul lagi |
| `OpenRPA.UIKit/` | Activity gaya UiPath (UI, SAP, Outlook) dengan import namespace otomatis |
| `OpenRPA.OutlookDesktop/` | Activity Outlook desktop (paket terpisah) |
| `tools/launcher/` | Launcher: shortcut OpenRPA Robot / Designer, update UIKit otomatis |
| `tools/platform-msi/` | Installer: `OpenRPA.msi` (OpenRPA hasil build kita), `OpenRPA-Platform.msi`, `OpenRPA-Platform-Setup.exe` |
| `tools/activity-sdk/` | SDK untuk membuat paket activity sendiri |
| `workflows/` | Contoh flow, misalnya `Outlook_SAP_Attachments.xaml` |

## Build dan rilis (otomatis, tanpa Visual Studio)

| Workflow | Kapan jalan | Hasil |
|---|---|---|
| Release OpenRPA Platform | push yang mengubah kode OpenRPA, UIKit, launcher, atau installer | GitHub Release `uikit-v1.0.N` berisi Setup.exe, Deploy zip, UIKit, SDK |
| Build OpenRPA app | push | artifact `OpenRPA-portable` (zip untuk dicoba langsung) |
| Build OpenRPA.OutlookDesktop | push ke `OpenRPA.OutlookDesktop/` | paket `.nupkg` |

User cukup memasang `OpenRPA-Platform-Setup-<versi>.exe` dari Release terbaru (nomor versi ada di nama file, sama dengan tag rilis `uikit-v<versi>`).

## Rencana

1. **Fase 1, perbaiki OpenRPA yang sekarang** (tray, jendela): kode selesai, sedang dicoba di PC.
2. **Fase 2, OpenRPA Assistant** (Tauri/Rust): aplikasi tray modern untuk menjalankan robot.
3. **Fase 3, Designer gaya UiPath**: Compact mode, panel Properties, layout.
