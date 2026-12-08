# RPA Challenge dengan OpenRPA

Project OpenRPA untuk https://rpachallenge.azurewebsites.net/: baca `challenge.xlsx`,
isi form 10 kali (posisi field diacak tiap ronde), lalu catat hasilnya.

## Isi

| File | Fungsi |
| --- | --- |
| `RPAChallenge.rpaproj` | File project untuk Import di OpenRPA |
| `RPAChallenge.xaml` | Versi dengan ekstensi browser OpenRPA (`ExecuteScript`) |
| `RPAChallenge_CDP.xaml` | Versi **tanpa ekstensi**: Chrome, Edge atau Lightpanda lewat Chrome DevTools Protocol |
| `RPAChallenge_WebView.xaml` | Versi **tanpa admin**: menjalankan skrip Python + pywebview (Edge WebView2) lewat `StartProcess` |
| `webview/rpa_challenge_webview.py` | Skrip Python untuk versi WebView |
| `RPAChallenge_CDP.vb` | Kode VB yang sama dengan isi `InvokeCode` di atas, untuk ditempel manual bila perlu |

## Versi tanpa admin: Python + webview (`RPAChallenge_WebView.xaml`)

Tidak butuh hak admin, ekstensi, maupun port debugging. Halaman dibuka di jendela
pywebview, yang di Windows memakai Microsoft Edge WebView2 (sudah ada di Windows 10/11).

Persiapan sekali per user robot, semuanya tanpa admin:

1. Python: pasang dari python.org dengan pilihan "Install for me only" (centang
   "Add python.exe to PATH"), atau dari Microsoft Store.
2. Paket Python:

   ```bat
   python -m pip install --user pywebview openpyxl
   ```

3. Salin `webview\rpa_challenge_webview.py` ke folder yang sama dengan `challenge.xlsx`
   (default `%USERPROFILE%\Downloads`). Import di OpenRPA hanya membawa file `.xaml`,
   jadi skrip ini harus disalin sendiri.

Skripnya bisa dicoba langsung tanpa OpenRPA:

```bat
python rpa_challenge_webview.py challenge.xlsx hasil.txt --keep-open
```

Di OpenRPA: Import `RPAChallenge_WebView.xaml`, lalu Play. Alurnya: cek skrip ada →
`StartProcess` menjalankan `python rpa_challenge_webview.py <excel> <file hasil> --url <url>`
dan menunggu selesai (maks. 10 menit) → isi file hasil ditulis ke Output.

Argumen (opsional): `excelfile`, `script` (path skrip), `python` (path `python.exe` bila
tidak ada di PATH), `url`.

Diuji di Linux dengan backend Qt pywebview terhadap tiruan form challenge: 10/10 ronde,
termasuk nama dengan apostrof, baris kosong dan nomor telepon yang tersimpan sebagai
angka. Belum diuji di Windows/WebView2 dan di halaman challenge asli.

## Versi tanpa ekstensi (`RPAChallenge_CDP.xaml`)

### Dengan Chrome Headless Shell (portable, tanpa admin)

Chrome versi headless resmi dari Google dalam bentuk zip: cukup diekstrak, tanpa installer
dan tanpa admin. Di PC lain cukup salin foldernya.

1. Buka https://googlechromelabs.github.io/chrome-for-testing/ , bagian **Stable**, cari
   baris `chrome-headless-shell` / `win64`, unduh zip-nya
   (`chrome-headless-shell-win64.zip`). Alternatif bila ada Node.js:
   `npx @puppeteer/browsers install chrome-headless-shell@stable`.
2. Ekstrak ke `%USERPROFILE%\Tools\`, sehingga ada
   `%USERPROFILE%\Tools\chrome-headless-shell-win64\chrome-headless-shell.exe`.
3. Di OpenRPA, jalankan `RPAChallenge_CDP` dengan argumen
   `browserpath` = `%USERPROFILE%\Tools\chrome-headless-shell-win64\chrome-headless-shell.exe`.
   Workflow menyalakannya sendiri dengan port debugging 9222 dan profil di `%TEMP%`.
4. Tidak ada jendela yang muncul; hasilnya di Output. Proses headless shell tetap hidup
   setelah selesai (tutup lewat Task Manager bila perlu, atau biarkan dipakai run
   berikutnya).

Alur CDP-nya sudah diuji terhadap Chrome Headless Shell versi Linux pada tiruan form:
10/10 ronde.


Dipakai bila ekstensi OpenRPA tidak bisa dipasang (misalnya diblokir Group Policy).
Workflow ini tetap `ReadExcel` → isi form, tetapi browser dikendalikan dari `InvokeCode`
(VB) lewat port debugging browser (CDP), bukan lewat ekstensi:

1. Cek `http://127.0.0.1:9222/json/version`. Bila tidak ada yang menjawab dan
   `browser` = `chrome`/`msedge`, browser dijalankan otomatis dengan
   `--remote-debugging-port=9222` dan profil terpisah di `%TEMP%` (profil Chrome harian
   tidak tersentuh; Chrome versi baru memang menolak port debugging pada profil default).
2. Buka tab baru (`Target.createTarget`), attach, lalu `Page.navigate` ke challenge.
3. Tunggu tombol Start, tekan, lalu untuk tiap baris Excel jalankan JavaScript pengisi
   form yang sama (cocokkan label, cadangan `ng-reflect-name`) dan Submit.
4. Pesan hasil ditulis ke Output. Browser dibiarkan terbuka.

Menjalankan:

1. Import `RPAChallenge_CDP.xaml` (atau import ulang `.rpaproj`).
2. Buka workflow-nya di designer, lalu **simpan sekali** sebelum Play. Saat dibuka,
   designer mengisi daftar namespace milik `InvokeCode`; tanpa langkah ini muncul error
   "InvokeCode is missing namespaces".
3. Play.

Bila workflow tetap gagal dibuka (misalnya "XAML Node Stream: ..."), buat manual:
`ReadExcel` (Filename = path challenge.xlsx, UseHeaderRow = True, DataSet = `ds`) →
`Assign` `dt = ds.Tables(0)` → `InvokeCode` (Language VB) berisi kode dari
`RPAChallenge_CDP.vb`. Buat juga variabel/argumen `site`, `browser`, `cdp` (String),
`message` (String) dan `rounds` (Int32), karena kode itu memakainya.

Argumen tambahan:

| Argumen | Default | Keterangan |
| --- | --- | --- |
| `browser` | `chrome` | `chrome`, `msedge` atau `lightpanda` |
| `cdp` | `http://127.0.0.1:9222` | Alamat port debugging |

Hambatan yang mungkin:

- Policy `RemoteDebuggingAllowed = false` di Chrome/Edge memblokir port debugging. Kalau
  Chrome diblokir, coba `browser = msedge` (policy-nya terpisah), atau Lightpanda.
- `InvokeCode` butuh assembly `OpenRPA.Script` (bawaan installer OpenRPA).

### Dengan Lightpanda

[Lightpanda](https://github.com/lightpanda-io/browser) adalah browser headless (tanpa
jendela) yang juga melayani CDP, jadi workflow yang sama bisa memakainya dengan
`browser = lightpanda`. Catatan:

- Lightpanda tidak menyediakan build Windows native; di Windows jalankan lewat WSL2.
  Port WSL2 diteruskan ke `127.0.0.1` Windows secara default:

  ```bash
  ./lightpanda serve --host 127.0.0.1 --port 9222
  ```

- Workflow tidak menjalankan Lightpanda sendiri; server di atas harus sudah hidup.
- Headless: prosesnya tidak terlihat, hanya hasil di Output.
- Dukungan Web API Lightpanda belum selengkap Chrome. Halaman challenge memakai Angular;
  apakah Angular-nya berjalan penuh di Lightpanda belum bisa dipastikan dari sini.
- Tidak ada ekstensi yang perlu dipasang di PC, jadi tidak bentrok dengan Group Policy
  ekstensi browser.

## Alur (versi ekstensi)

1. `ReadExcel` (OpenRPA.Utilities) membaca sheet pertama, baris 1 = header. Excel tidak
   perlu terpasang.
2. `OpenURL` membuka halaman challenge di Chrome, tunggu 3 detik.
3. `ExecuteScript` menekan tombol **Start**.
4. `ForEachDataRow`: tiap baris dibuat jadi objek JavaScript
   (`{'firstname':'John', 'lastname':'Smith', ...}`), lalu `ExecuteScript` mengisi setiap
   input berdasarkan teks label-nya (sama dengan header Excel, tanpa spasi dan huruf kecil),
   dengan cadangan atribut `ng-reflect-name`, lalu menekan **Submit**. Karena dicocokkan
   lewat label, urutan field yang diacak tidak berpengaruh dan tidak ada selector yang perlu
   direkam.
5. Bila kurang dari 7 field terisi, workflow berhenti dengan pesan error ronde ke berapa.
6. Pesan hasil ("Congratulations ... success rate ... time") ditulis ke Output.

## Cara pakai

1. Pasang ekstensi OpenRPA di Chrome dan pastikan aktif.
2. Unduh `challenge.xlsx` dari halaman challenge ke `%USERPROFILE%\Downloads\challenge.xlsx`
   (atau isi argumen `excelfile` dengan path lain).
3. Di OpenRPA: **Import** → pilih `RPAChallenge.rpaproj`. Workflow di folder yang sama ikut
   terimpor.
4. Buka workflow, simpan sekali di designer, lalu **Play**.

Argumen (opsional, huruf kecil):

| Argumen | Default |
| --- | --- |
| `excelfile` | `%USERPROFILE%\Downloads\challenge.xlsx` |
| `url` | `https://rpachallenge.azurewebsites.net/` |

Dari command line:

```bat
OpenRPA.exe -workflowid RPAChallenge.xaml -excelfile "C:\data\challenge.xlsx"
```

## Catatan teknis

- Ekstensi OpenRPA menjalankan script sebagai isi function
  (`function doexecutescript() { ... }`), jadi setiap script diawali `return`.
  Ekstensi versi lama di `addon2/` menjalankan kode apa adanya; jika memakai itu, hapus
  kata `return` di depan ketiga script.
- `ExecuteScript` mengganti `{{nama}}` dengan nilai variabel workflow, jadi script tidak
  boleh berisi kurung kurawal ganda.
- Nilai Excel di-escape (`\` dan `'`) sebelum dimasukkan ke JavaScript.
- Setelah mengisi, script mengirim event `input` agar Angular di halaman membaca nilainya.

## Status pengujian

- Versi CDP: alur protokolnya (`/json/version` → `Target.createTarget` →
  `Target.attachToTarget` → `Page.navigate` → `Runtime.evaluate`) diuji di Linux dengan
  klien yang meniru kode VB, terhadap tiruan form challenge (10 ronde, field diacak):
  lolos 10/10 ronde di **Lightpanda** (nightly) dan di Chromium headless. Kode VB-nya
  sendiri dan halaman challenge asli (Angular) belum diuji.

- Lolos `validate_xaml.py` (0 error, 0 warning).
- Script isi-form diuji di Chromium terhadap tiruan form challenge dengan urutan field
  diacak: 7 dari 7 field terisi benar dan Submit tertekan sekali.
- Belum dijalankan di OpenRPA pada Windows, dan halaman challenge asli tidak bisa dibuka
  dari lingkungan ini, jadi struktur DOM asli belum dicek langsung. Bila tombol Start atau
  field tidak ditemukan, workflow berhenti dengan pesan error yang jelas.
