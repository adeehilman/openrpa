# OpenRPA Platform (MSI)

`OpenRPA-Platform.msi` memasang launcher OpenRPA seperti `UiPathPlatformRobot.msi`. Pemasangannya per-user, **tanpa admin**.

Yang dipasang:

| Bagian | Isi |
|---|---|
| Launcher | `%LOCALAPPDATA%\Programs\OpenRPA-Platform\` |
| Shortcut Desktop + Start Menu | **OpenRPA Robot** (mode agent) dan **OpenRPA Designer** |
| Start Menu | **Check for OpenRPA updates** (pasang update sekarang) |
| Task Scheduler | `OpenRPA Platform Update`: cek update plugin saat logon dan tiap 4 jam. Update dipasang hanya saat OpenRPA tertutup |
| Setting | `HKCU\Software\OpenRPA-Platform` (`ServerUrl`, `UpdateSource`, `Repo`, `OpenRPAPath`) |
| Start Menu | **OpenRPA Package Manager**: paket activity dari server paket, Install / Update / Rollback / Uninstall, pasang dari file untuk tes |
| Start Menu | **About OpenRPA Platform**: versi Platform, plugin UIKit, OpenRPA, server, mode, cek update terakhir |

## Pemasangan

**PC user (sekali klik):** jalankan `OpenRPA-Platform-Setup-<versi>.exe` (misalnya `OpenRPA-Platform-Setup-1.0.36.exe`) dari GitHub Release. Setup ini memasang OpenRPA **hasil build dari repo ini** (`OpenRPA.msi`: OpenRPA + plugin, per-user ke `%LOCALAPPDATA%\Programs\OpenRPA`, dengan perbaikan tray: klik kanan → Exit, jendela selalu muncul lagi) lalu OpenRPA Platform, menampilkan versi dan lisensi, dan di akhir ada tombol **Launch** untuk membuka OpenRPA Robot.

**IT:** `OpenRPA-Platform-Deploy-<versi>.zip` berisi `1-OpenRPA.msi`, `2-OpenRPA-Platform.msi`, dan `install.cmd`. Pasang dengan urutan itu, atau jalankan `install.cmd /qn SERVERURL=...`.

`OpenRPA-Platform.msi` saja (tanpa OpenRPA) hanya untuk PC yang sudah punya OpenRPA.

PC yang dulu memasang OpenRPA resmi (Program Files) boleh membiarkannya: launcher memakai `%LOCALAPPDATA%\Programs\OpenRPA` lebih dulu. Untuk merapikan, uninstall "OpenRPA" versi lama dari Apps (perlu admin).

Properti untuk MSI Platform (berlaku juga untuk `Setup.exe` dan `install.cmd`), dengan server dan sumber update perusahaan:

```
msiexec /i OpenRPA-Platform.msi SERVERURL=wss://rpa.perusahaan.local/ UPDATESOURCE=\\fileserver\rpa\plugins /qn
```

| Properti | Default | Isi |
|---|---|---|
| `SERVERURL` | `wss://openrpa.adehilman.my.id/` | Alamat server OpenCore (`wss://` atau `ws://`) |
| `UPDATESOURCE` | `github` | `github`, atau folder/share berisi `latest.json` + `OpenRPA.UIKit.zip` |
| `REPO` | `adeehilman/openrpa` | Repo GitHub untuk `UPDATESOURCE=github` |
| `OPENRPAPATH` | (cari otomatis) | Path `OpenRPA.exe` bila tidak ditemukan otomatis |
| `PACKAGEFEED` | (kosong) | Server paket perusahaan, mis. `http://rpa-server:5000`. Bila diisi, PC memasang **set robot** (UIKit + paket tim) dari server itu, bukan UIKit dari `UPDATESOURCE`, dan server itu ditambahkan ke `%APPDATA%\NuGet\NuGet.Config` sehingga Package Manager bawaan OpenRPA (Open project → proyek → Open package manager) bisa memasang paket tim sebagai dependencies proyek |
| `CHANNEL` | `stable` | Set yang diikuti PC ini: `stable` (semua) atau `pilot` (PC uji) |

Saat upgrade ke versi MSI yang lebih baru, sertakan lagi properti yang sama. Kalau tidak, nilai default yang dipakai.

## Log

`%LOCALAPPDATA%\OpenRPA-Launcher\launcher.log`, termasuk baris `[task]` dari pendaftaran task.

## Uninstall

*Settings → Apps → OpenRPA Platform → Uninstall*. Shortcut, task, dan file launcher ikut terhapus. Bila dipasang lewat `Setup.exe`, OpenRPA juga ikut dihapus. `settings.json`, workflow lokal, dan plugin yang sudah terpasang tetap ada.
