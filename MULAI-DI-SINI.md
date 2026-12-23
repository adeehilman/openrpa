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
4. **Fase 4, project per folder dan publish berversi**: development dan live dipisah, seperti UiPath (rincian di bawah).

## Fase 4: project per folder dan publish berversi

**Masalah sekarang:** project dan workflow disimpan sebagai data di server OpenFlow. Begitu workflow disimpan,
robot langsung memakai versi itu, jadi tidak ada pemisahan development dan live, tidak ada nomor versi, dan
project tidak bisa disimpan di Git.

**Tujuan:**

| | Development (Designer) | Live (Robot) |
|---|---|---|
| Sumber | Folder project di disk | Paket hasil Publish |
| Isi | `project.json` + file `.xaml` | `NamaProject.<versi>.nupkg` |
| Diubah oleh | Developer, bebas disimpan berkali-kali | Hanya lewat Publish |
| Versi | Selalu yang terbaru di folder | Versi tertentu, misalnya 1.2.0; bisa rollback |

**Rancangan:**
1. **Project = folder**, misalnya `Documents\OpenRPA\Projects\Invoice SAP\`:
   - `project.json`: nama, versi, deskripsi, workflow utama (Main), paket yang dibutuhkan (dependencies).
   - `Main.xaml` dan workflow lain, boleh di subfolder.
   - Designer: **New Project** membuat folder ini, **Open Project** memilih folder, **Save** menulis file `.xaml`.
     Folder ini bisa langsung di-commit ke Git.
2. **Publish:** tombol **Publish** di Designer, dengan alur:
   - isi nomor versi (otomatis naik, misalnya 1.0.3 → 1.0.4) dan catatan rilis;
   - project dicek dulu (semua workflow bisa dibuka, paket tersedia);
   - project dibungkus menjadi `NamaProject.<versi>.nupkg`;
   - paket diunggah ke server paket (BaGetter, yang sudah dipakai Package Manager).
3. **Robot hanya menjalankan versi yang sudah di-publish:**
   - tiap robot set (channel **pilot** / **stable**, sudah ada di Platform) menunjuk ke satu versi per project;
   - naikkan versi: pilot dulu, lalu stable;
   - **rollback** = tunjuk kembali ke versi sebelumnya.
   - OpenRPA Assistant (Fase 2) menampilkan project dan versi yang aktif, lalu menjalankannya.
4. **Kompatibel dengan yang lama:** project lama di server tetap bisa dibuka, dan ada tombol **Export ke folder**
   untuk memindahkannya ke format baru.

**Urutan pengerjaan:** (a) format `project.json` + Open/Save folder di Designer → (b) tombol Publish ke `.nupkg`
→ (c) unggah ke server paket + pilihan versi per channel → (d) robot dan Assistant menjalankan versi yang
di-publish → (e) rollback dan riwayat versi.

