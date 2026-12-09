# OpenRPA Launcher (v2)

Launcher ini berperan seperti **UiPath Assistant**. Setiap kali dibuka, launcher:

1. mengarahkan OpenRPA ke server kita (`wsurl` di `settings.json`);
2. memilih mode: **agent** (jendela robot: daftar robot + Play) untuk user, atau **designer** untuk developer;
3. memasang plugin **OpenRPA.UIKit** versi terbaru dari GitHub Releases atau folder/share internal;
4. membuat shortcut di Desktop (hanya pertama kali);
5. membuka OpenRPA.

Tidak butuh hak admin.

## Pemasangan di PC user

1. Pasang OpenRPA dari MSI (per-user).
2. Unduh `OpenRPA-Launcher.zip` dari [Releases](https://github.com/adeehilman/openrpa/releases), lalu ekstrak ke misalnya `%USERPROFILE%\Tools\OpenRPA-Launcher`.
3. **Tutup OpenRPA**, termasuk ikon di tray. Lalu double-click `Start-OpenRPA.cmd`.
4. Login di browser yang terbuka, memakai akun user (misalnya `user1`).
5. Untuk pemakaian berikutnya, buka lewat shortcut **OpenRPA Robot** di Desktop.

Developer memakai `Start-OpenRPA-Designer.cmd`, yang membuat shortcut **OpenRPA Designer**. Server dan update plugin-nya sama dengan versi user, bedanya OpenRPA dibuka dalam mode designer.

## Konfigurasi: `launcher.config.json`

```json
{
  "serverUrl": "wss://openrpa.adehilman.my.id/",
  "mode": "agent",
  "shortcutName": "OpenRPA Robot",
  "updateSource": "github",
  "repo": "adeehilman/openrpa",
  "openrpaPath": ""
}
```

| Key | Isi |
|---|---|
| `serverUrl` | Alamat server OpenCore. Di perusahaan, misalnya `wss://rpa.perusahaan.local/`. Kosong = setting tidak diubah |
| `mode` | `agent` (user/robot), `designer` (developer), atau kosong = tidak diubah |
| `shortcutName` | Nama shortcut di Desktop. Kosong = tidak membuat shortcut |
| `updateSource` | `github`, atau folder/share internal, misalnya `\\fileserver\rpa\openrpa-plugins` (di JSON tulis `\\\\fileserver\\rpa\\openrpa-plugins`) |
| `openrpaPath` | Isi hanya kalau `OpenRPA.exe` tidak ditemukan otomatis |

Folder internal berisi `OpenRPA.UIKit.zip` dan `latest.json`:

```json
{ "tag": "uikit-v1.0.5", "asset": "OpenRPA.UIKit.zip", "notes": "What's new: ..." }
```

## Yang dilakukan pada settings.json

- Hanya key `wsurl` dan `isagent` yang diubah. Key lain tetap.
- Kalau server berganti, login lama (`jwt`, `password`, `username`) dihapus, sehingga OpenRPA meminta login ke server baru.
- Sebelum diubah, salinan file lama disimpan di `%LOCALAPPDATA%\OpenRPA-Launcher\settings-backup\`.
- Kalau OpenRPA masih berjalan, settings tidak diubah. Launcher menampilkan pesan agar OpenRPA ditutup dulu.

## Opsi

```
Start-OpenRPA.cmd -SignOut        # hapus login tersimpan, untuk ganti akun (misalnya dev1 ke user1)
Start-OpenRPA.cmd -CheckOnly      # hanya cek: apa yang akan diubah dan apakah ada update
Start-OpenRPA.cmd -NoUpdate       # lewati update plugin
Start-OpenRPA.cmd -NoStart        # siapkan semuanya tanpa membuka OpenRPA
Start-OpenRPA.cmd -ServerUrl wss://server-lain/ -Mode designer
```

Log ada di `%LOCALAPPDATA%\OpenRPA-Launcher\launcher.log`. Versi plugin yang terpasang dicatat di `installed.json`, dan DLL lama disimpan di `backup\<tag>`.

## Batasan

- Hanya plugin yang di-update. Aplikasi OpenRPA dari MSI tidak diubah.
- Unattended dengan login otomatis (`noweblogin` + password) belum diatur oleh launcher.
- Repo saat ini public, jadi rilis bisa diunduh tanpa login. Kalau repo dipindah ke private, pakai `updateSource` folder internal atau tambahkan token.
