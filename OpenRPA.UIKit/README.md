# OpenRPA.UIKit

Plugin OpenRPA yang meniru cara kerja **modern UI automation** di UiPath, supaya developer yang terbiasa dengan UiPath bisa langsung bekerja di OpenRPA. Activity-nya muncul di toolbox dalam kategori **OpenRPA.UIKit**.

## Activity

| Activity | Padanan UiPath | Fungsi |
|---|---|---|
| **Use Application/Browser** | Use Application/Browser | Indicate jendela aplikasi sekali. Semua activity UIKit di dalamnya bekerja di jendela itu. Bisa membuka aplikasinya kalau belum terbuka, dan menutupnya di akhir |
| **Click** | Click | Klik target. Single/Double, Left/Right/Middle, HardwareEvents atau Simulate, modifier Ctrl/Shift/Alt, offset |
| **Type Into** | Type Into | Mengetik ke field. Mendukung `[k(enter)]`, `[k(tab)]`, `[d(ctrl)]a[u(ctrl)]`, Secure text, Empty field |
| **Get Text** | Get Text | Membaca teks/nilai target ke variabel |
| **Check App State** | Check App State | Menunggu target, lalu menjalankan cabang *Target appears* atau *Target does not appear* |
| **Extract Table Data** | Extract Table Data | Indicate tabel/grid/list di aplikasi desktop → DataTable. Tombol **Preview data** menampilkan 50 baris pertama. (Web: OpenRPA.NM Get Table) |
| **Keyboard Shortcuts** | Keyboard Shortcuts | Mengirim `Ctrl+S`, `Alt+F4`, `F5`, atau notasi UiPath `[d(ctrl)][k(s)][u(ctrl)]`. Ada tombol **Record** |
| **SAP Logon** | SAP Logon | Scope: membuka SAP Logon dari path-nya, membuka koneksi berdasarkan nama, lalu activity di **Do** bekerja di jendela SAP itu |
| **SAP Login** | SAP Login | Mengisi client, user, password (SecureString dari Get Credentials), bahasa; menangani popup multiple logon; gagal dengan pesan SAP bila login ditolak. Kalau sesi **sudah login**, dilewati tanpa error (opsi *If already logged in* = Skip/Fail; output *Already logged in*); tetap gagal bila yang login user atau client lain |
| **SAP Check Logged In** | (Check App State untuk SAP) | Cek tanpa error apakah ada sesi SAP yang sudah login: output *Logged in* (True/False), user, client, session id. Aman walau SAP Logon belum dibuka; cocok dipakai di If |
| **SAP Get Table** | Get Table / Extract (SAP) | Grid ALV (GridView) atau table control SAP → DataTable, scroll otomatis supaya semua baris terbaca. Isi `Table id` dari SAP Script Recording |
| **SAP Call Transaction** | Call Transaction | Menjalankan T-code (seperti `/nVA01`), gagal bila SAP memberi pesan error |
| **Get Outlook Mail Messages** | Get Outlook Mail Messages | Email dari folder Outlook desktop: hanya belum dibaca, subjek/pengirim mengandung, sejak tanggal, hanya yang berlampiran, maksimal N, tandai dibaca. Output `List(Of OutlookMail)` untuk For Each |
| **Save Email Attachments** | Save Attachments | Simpan lampiran ke folder, filter `*.xlsx;*.xls`, lewati gambar di badan email. Output daftar path |
| **Move Outlook Mail Message** | Move Mail Message | Pindahkan email ke folder lain, mis. `Inbox\Processed` |
| **Mark Email As Read** | Mark As Read | Tandai dibaca / belum dibaca |
| **Send Outlook Mail Message** | Send Outlook Mail Message | Kirim email (To/Cc/Bcc, HTML, lampiran, akun pengirim) atau simpan sebagai draft |
| **Reply To Outlook Mail Message** | Reply To | Balas / balas semua, dengan lampiran |
| **Set Text (Target)** | Set Text | Indicate field, lalu tulis nilainya langsung (tanpa keyboard) atau diketik. Tidak mengenal kode tombol `[k(enter)]`; untuk itu pakai Type Into |
| **Message Box**, **UIKit Version** | Message Box | Utilitas |

## Cara pakai (mirip UiPath)

```
Use Application/Browser   [Indicate application → klik jendela SAP Logon/Chrome/Notepad]
 ├─ Type Into          [Indicate target → field Username]   "admin"
 ├─ Type Into          [Indicate target → field Password]   Secure text
 ├─ Click              [Indicate target → tombol Log On]
 ├─ Check App State    [Indicate target → label "Welcome"]
 │    ├─ Target appears         → lanjut
 │    └─ Target does not appear → Throw
 ├─ Get Text           → out_Status
 └─ Keyboard Shortcuts "Ctrl+S"
```

1. Tarik **Use Application/Browser** ke designer, klik **Indicate application**. OpenRPA bersembunyi; arahkan mouse ke aplikasi (jendelanya diberi kotak biru), lalu klik. Selector jendela, screenshot, dan path program terisi otomatis. **Esc** membatalkan.
2. Tarik activity lain ke dalam kotak **Do**, lalu klik **Indicate target on screen** di masing-masing (kotak hijau, klik elemennya). Jendela aplikasi dari Use Application/Browser (atau SAP Logon) otomatis dibawa ke depan, dan hanya elemen di aplikasi itu, termasuk dialog dan menunya, yang bisa dipilih. Klik di luar diabaikan (bunyi beep). Kalau aplikasinya belum terbuka, OpenRPA menawarkan membukanya. Klik saat indicate tidak diteruskan ke aplikasi, jadi tombolnya tidak ikut tertekan.
3. **Selector...** membuka jendela selector OpenRPA (padanan UI Explorer) untuk mengedit selector. **Highlight** mencari target sekarang dan memberinya garis merah.

## Outlook (mirip UiPath)

```
Get Outlook Mail Messages  Folder "Inbox", Subject contains "Invoice", Only unread, With attachments only → mails
For Each mail In mails
 ├─ Save Email Attachments  mail, "C:\RPA\Input", "*.xlsx"  → files
 ├─ (baca Excel, For Each baris, ...)
 ├─ Move Outlook Mail Message  mail, "Inbox\Processed"
 └─ Reply To Outlook Mail Message  mail, "Sudah diproses"
```

Memakai Outlook **desktop (classic)** lewat COM, tanpa DLL Office tambahan. New Outlook dan Outlook web tidak punya antarmuka otomasi. Nama folder standar (Inbox, Sent Items, Drafts) berlaku di Outlook bahasa apa pun. `OutlookMail` menyimpan EntryId, jadi email tetap bisa dipindah/dibalas di activity berikutnya.

## SAP (mirip UiPath)

```
Get Credentials ("SAP_PRD")                → username, password (SecureString)
SAP Logon   SAP Logon path, Connection name "PRD - Production"
 └─ Do
     ├─ SAP Login            Client "100", User username, Password password, Language "EN"
     ├─ SAP Call Transaction "VA01"
     └─ Type Into / Click / Get Text / Check App State  (bekerja di jendela SAP itu)
```

**Indicate field SAP**: di jendela SAP, indicate memakai SAP GUI Scripting, jadi yang tersorot adalah field-nya (mis. `wnd[0]/usr/ctxtP_FILE`), bukan seluruh layar. Set Text, Type Into, Click, Get Text, Check App State dan Extract Table Data memakai target itu. Fuzzy dan Anchor tidak berlaku karena id SAP sudah pasti.

**SAP Logon** adalah scope seperti di UiPath: membuka SAP Logon dari path-nya bila belum jalan, membuka koneksi sesuai nama di daftar SAP Logon (atau memakai yang sudah terbuka), lalu semua activity di **Do** bekerja di jendela SAP itu. **SAP Login** dan **SAP Call Transaction** otomatis memakai sesi dari scope di atasnya, baik **SAP Logon** maupun **Use Application/Browser** yang menunjuk jendela SAP, jadi Session id tidak perlu diisi.

Memakai SAP GUI Scripting langsung (tanpa SAP bridge OpenRPA). Syarat: scripting aktif di SAP GUI (*Options → Accessibility & Scripting → Scripting*) dan di server SAP (`sapgui/user_scripting = TRUE`, minta Basis).

## AutoDesigner (untuk paket activity tanpa XAML)

`OpenRPA.UIKit.Designers.AutoDesigner` membuat tampilan activity otomatis dari propertinya: argumen Input/Output/Required jadi kotak isian, properti bertipe `Activity` jadi kotak drop. Dipakai oleh paket buatan tim lewat `tools/activity-sdk`.

## Targeting methods

Setiap target dicari berurutan, seperti *Targeting methods* di UiPath:

1. **Strict selector**: selector OpenRPA biasa. Semua atribut harus cocok.
2. **Fuzzy selector**: elemen dengan ControlType sama diberi skor kemiripan (AutomationId 35%, Name 35%, ClassName 20%, ControlType 10%). Skor tertinggi di atas `Fuzzy threshold` (default 0.7) dipakai.
3. **Anchor**: cari label berdasarkan teksnya, lalu ambil elemen tipe sama terdekat di sisi `Right`, `Left`, `Below`, atau `Above`.

Di dalam Use Application/Browser, Fuzzy dan Anchor hanya mencari di jendela aplikasi itu, dan hasil Strict di jendela lain diabaikan.

Properti umum: `Timeout`, `Continue on error`, `Delay before` (200 ms), `Delay after` (300 ms), output `Element` (bisa dipakai activity OpenRPA lain).

## Batasan saat ini

- Aplikasi desktop Windows dan browser lewat UI Automation; field SAP GUI lewat SAP GUI Scripting. Selector browser lewat ekstensi (NM) belum dipakai oleh activity ini.
- SAP: grid ALV di-indicate sebagai satu grid (untuk Extract Table Data), belum per sel atau per tombol toolbar grid.
- Belum ada Object Repository (fase berikutnya).
- Toolbox OpenRPA mengelompokkan per assembly, jadi semuanya ada di kategori **OpenRPA.UIKit**.

## Build dan rilis

Setiap push yang mengubah folder ini membuat GitHub Release `uikit-v1.0.<n>` lewat `.github/workflows/release-uikit.yml`. Developer RPA mendapatkannya lewat launcher di `tools/launcher`.

Status: kode dikompilasi di runner Windows GitHub Actions, tetapi perilakunya belum diuji di OpenRPA sungguhan.
