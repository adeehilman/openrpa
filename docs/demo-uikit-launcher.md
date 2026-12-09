# Skrip demo: fitur baru dan auto-update OpenRPA

Tujuan demo ini adalah membuktikan dua hal di depan tim dan atasan:

1. **Fitur ala UiPath bisa ditambahkan ke OpenRPA sendiri.** Contohnya activity *Set Text (Target)* dengan Strict, Fuzzy, dan Anchor.
2. **Developer RPA dapat update otomatis**, mirip UiPath. Cukup buka OpenRPA lewat launcher, tanpa install ulang dan tanpa admin.

Rekam layar dari Bagian B sampai D (Win + Alt + R di Xbox Game Bar, atau Snipping Tool → Record).

## A. Persiapan (sekali)

1. Buka <https://github.com/adeehilman/openrpa/releases>, lalu unduh **OpenRPA-Launcher.zip** dari rilis teratas.
2. Klik kanan zip → *Properties* → centang **Unblock** (kalau ada) → OK. Lalu ekstrak ke `%USERPROFILE%\Tools\OpenRPA-Launcher`.
3. Tutup OpenRPA kalau sedang terbuka.

## B. Pemasangan pertama lewat launcher

1. Double-click `Start-OpenRPA.cmd`.
2. Jendela hitam akan menampilkan kira-kira:
   ```
   Installed plugin : (none)
   Latest on GitHub : uikit-v1.0.2
   Downloading OpenRPA.UIKit.zip (10 KB) ...
   Updated plugin   :  -> uikit-v1.0.2
   Starting C:\Program Files\OpenRPA\OpenRPA.exe
   ```
3. Di OpenRPA, buka toolbox. Seharusnya ada kategori **OpenRPA.UIKit** berisi *Set Text (Target)* dan *UIKit Version*.
4. Buat workflow baru: tarik **UIKit Version** → Run. Jendela Output menampilkan `OpenRPA.UIKit 1.0.2 ... loaded from ...\OpenRPA\extensions\OpenRPA.UIKit.dll`.

📸 Screenshot: jendela launcher, toolbox, dan Output.

## C. Fitur baru: Set Text (Target)

Coba di halaman SCM, di field WO Number (`工單單號`):

1. Tarik **Get Element** (Windows) dan rekam field WO Number. Buka selector-nya dan copy JSON-nya.
2. Tarik **Set Text (Target)**. Isi:
   - `Text`: `"TEST123"`
   - `Selector`: JSON selector tadi (simpan di variabel string supaya tidak repot dengan tanda kutip)
   - Targeting methods: Strict ✔, Fuzzy ✔
   - Output `Used method` → variabel `metode`, lalu **WriteLine** `metode`
3. Run. Field terisi dan Output menampilkan `Strict`.
4. **Bukti fuzzy:** di selector, ubah sedikit nilai `Name` atau `AutomationId` di item terakhir (misalnya hapus 2 huruf), lalu Run lagi. Field tetap terisi dan Output menampilkan `Fuzzy`. Dengan OpenRPA biasa (Get Element), selector yang sama akan gagal.
5. **Bukti anchor (opsional):** matikan Strict dan Fuzzy, nyalakan Anchor, isi `Anchor text` = `工單單號` dan arah `Right`.

📸 Screenshot: properti activity, field yang terisi, dan Output `Fuzzy`.

## D. Bukti auto-update

1. Tutup OpenRPA.
2. Minta developer OpenRPA (Claude) melakukan perubahan kecil dan push. GitHub Actions akan otomatis menerbitkan versi baru (misalnya `uikit-v1.0.3`) dalam 1–2 menit.
3. Double-click `Start-OpenRPA.cmd` lagi. Launcher akan menampilkan `Updated plugin : uikit-v1.0.2 -> uikit-v1.0.3`.
4. Run workflow **UIKit Version** lagi. Output sekarang menampilkan `1.0.3`.

📸 Screenshot: launcher yang mendeteksi update dan Output versi baru.

## Kalau ada masalah

| Gejala | Penyebab yang mungkin | Yang perlu dikirim |
|---|---|---|
| `Update check skipped: ...` | github.com diblokir proxy kantor | Isi `%LOCALAPPDATA%\OpenRPA-Launcher\launcher.log` |
| `OpenRPA.exe not found` | OpenRPA terpasang di folder lain | Path OpenRPA.exe. Jalankan `Start-OpenRPA.cmd -OpenRPAPath "..."` |
| Kategori OpenRPA.UIKit tidak muncul di toolbox | DLL diblokir Windows, atau versi OpenRPA berbeda | Versi OpenRPA (Help/About) dan error di jendela Output saat start |
| Set Text gagal `no element found` | Selector atau ControlType tidak cocok | Selector JSON dan isi Output |
| Jendela cmd langsung tertutup atau muncul pesan *blocked by policy* | Kebijakan IT memblokir PowerShell | Screenshot pesannya |
