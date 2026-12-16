# OpenRPA Activity SDK

Untuk membuat **paket activity** OpenRPA sendiri (mirip custom activity package di UiPath) **tanpa Visual Studio dan tanpa membuka kode OpenRPA**. Paket cukup berisi file `.cs`; hasilnya satu `.nupkg` berisi satu DLL.

```
OpenRPA.ActivitySDK/
├─ lib/        DLL referensi OpenRPA + OpenRPA.UIKit (jangan diubah)
├─ template/   Package.csproj yang dipakai untuk setiap paket
├─ samples/    contoh: Company.Activities.Http (HTTP Request)
└─ build.sh    build satu paket → .nupkg
```

## Aturan paket

- **Satu folder = satu paket.** Nama folder = nama paket, misalnya `Company.Activities.Http`.
- Isi folder: **hanya `.cs`** (boleh di subfolder) dan opsional `README.md`. File lain diabaikan saat build.
- Tanpa `.xaml`. Tampilan activity di designer dibuat otomatis oleh **AutoDesigner** dari UIKit:
  ```csharp
  [Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
  ```
  AutoDesigner menampilkan argumen dengan `[Category("Input")]`, `[Category("Output")]` atau `[RequiredArgument]`, dan setiap properti bertipe `Activity` (misalnya `Body`) sebagai kotak drop. Label dari `[DisplayName]`, keterangan dari `[Description]`.
- **Versi baru boleh menambah, tidak boleh menghapus atau mengganti nama** class, properti, atau tipe properti. OpenRPA hanya memuat satu versi per PC, jadi workflow lama harus tetap jalan.
- Boleh memakai: .NET Framework 4.6.2 (termasuk `System.Net.Http`, `System.Data`, WPF), `OpenRPA.Interfaces` (mis. `Log`, `IElement`), dan `OpenRPA.UIKit` (targeting, sesi SAP, `UIKitTargetActivity`).

## Build

Butuh **.NET SDK 8** saja (Linux, WSL, atau Windows dengan Git Bash):

```bash
./build.sh samples/Company.Activities.Http 1.0.0
# → out/Company.Activities.Http.1.0.0.nupkg
```

Nantinya build ini dijalankan oleh **RPA Package Portal** (upload zip di web), sehingga PC developer tidak butuh apa pun. Lihat `docs/package-platform/PLAN.md`.

## Pasang manual untuk tes

Ekstrak `lib/net462/<Paket>.dll` dari `.nupkg` (file zip biasa) ke `Documents\OpenRPA\extensions` (atau `%APPDATA%\OpenRPA\extensions`), lalu buka ulang OpenRPA. Activity muncul di toolbox dengan kategori sesuai nama paket.
