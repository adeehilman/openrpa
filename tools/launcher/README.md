# OpenRPA Launcher

Launcher ini membuka OpenRPA, tapi sebelumnya memeriksa apakah ada plugin **OpenRPA.UIKit** versi baru di GitHub Releases dan memasangnya otomatis, mirip auto-update UiPath. Tidak butuh admin.

## Pemakaian

1. Unduh `OpenRPA-Launcher.zip` dari [Releases](https://github.com/adeehilman/openrpa/releases), lalu ekstrak ke misalnya `%USERPROFILE%\Tools\OpenRPA-Launcher`.
2. Klik kanan `Start-OpenRPA.cmd`, pilih *Send to > Desktop (create shortcut)*.
3. Selanjutnya buka OpenRPA lewat shortcut itu.

Yang terjadi setiap kali shortcut dibuka:

```
cek GitHub Releases (tag uikit-v*)
  ├─ ada versi lebih baru → unduh → unblock → backup DLL lama → copy ke Documents\OpenRPA\extensions
  ├─ sudah terbaru        → lewati
  └─ GitHub tidak bisa diakses → lewati
lalu jalankan OpenRPA
```

- Catatan kerja ada di `%LOCALAPPDATA%\OpenRPA-Launcher\launcher.log`.
- Versi terpasang dicatat di `installed.json`.
- DLL lama disimpan di `backup\<tag>` (untuk rollback manual).

## Opsi

```
Start-OpenRPA.cmd -CheckOnly                 # hanya cek, tidak memasang apa pun
Start-OpenRPA.cmd -NoStart                   # pasang update tanpa membuka OpenRPA
Start-OpenRPA.cmd -OpenRPAPath "D:\Apps\OpenRPA\OpenRPA.exe"
```

## Batasan

- Kalau OpenRPA sedang terbuka, DLL terkunci, jadi update ditunda sampai launcher dijalankan lagi setelah OpenRPA ditutup.
- Yang di-update hanya plugin. Aplikasi OpenRPA dari MSI tidak diubah.
- Repo saat ini public, jadi rilis bisa diunduh tanpa login. Kalau repo dipindah ke private, launcher perlu token.
