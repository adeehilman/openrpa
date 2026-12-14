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

OpenRPA sendiri tetap dipasang dari MSI resminya, **sebelum** MSI ini.

## Pemasangan

Manual: double-click `OpenRPA-Platform.msi`.

Lewat IT (GPO/SCCM), dengan server dan sumber update perusahaan:

```
msiexec /i OpenRPA-Platform.msi SERVERURL=wss://rpa.perusahaan.local/ UPDATESOURCE=\\fileserver\rpa\plugins /qn
```

| Properti | Default | Isi |
|---|---|---|
| `SERVERURL` | `wss://openrpa.adehilman.my.id/` | Alamat server OpenCore (`wss://` atau `ws://`) |
| `UPDATESOURCE` | `github` | `github`, atau folder/share berisi `latest.json` + `OpenRPA.UIKit.zip` |
| `REPO` | `adeehilman/openrpa` | Repo GitHub untuk `UPDATESOURCE=github` |
| `OPENRPAPATH` | (cari otomatis) | Path `OpenRPA.exe` bila tidak ditemukan otomatis |

Saat upgrade ke versi MSI yang lebih baru, sertakan lagi properti yang sama. Kalau tidak, nilai default yang dipakai.

## Log

`%LOCALAPPDATA%\OpenRPA-Launcher\launcher.log`, termasuk baris `[task]` dari pendaftaran task.

## Uninstall

*Settings → Apps → OpenRPA Platform → Uninstall*. Shortcut, task, dan file launcher ikut terhapus. OpenRPA, `settings.json`, dan plugin yang sudah terpasang tidak dihapus.
