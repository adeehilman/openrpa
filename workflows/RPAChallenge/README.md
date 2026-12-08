# RPA Challenge dengan OpenRPA

Project OpenRPA untuk https://rpachallenge.azurewebsites.net/: baca `challenge.xlsx`,
isi form 10 kali (posisi field diacak tiap ronde), lalu catat hasilnya.

## Isi

| File | Fungsi |
| --- | --- |
| `RPAChallenge.rpaproj` | File project untuk Import di OpenRPA |
| `RPAChallenge.xaml` | Versi dengan ekstensi browser OpenRPA (`ExecuteScript`) |
| `RPAChallenge_CDP.xaml` | Versi **tanpa ekstensi dan tanpa admin**: Chrome, Edge, Chrome Headless Shell atau Lightpanda lewat Chrome DevTools Protocol (skrip PowerShell) |
| `RPAChallenge_WebView.xaml` | Versi **tanpa admin**: menjalankan skrip Python + pywebview (Edge WebView2) lewat `StartProcess` |
| `webview/rpa_challenge_webview.py` | Skrip Python untuk versi WebView |
| `cdp/rpa_challenge_cdp.ps1` | Salinan skrip PowerShell yang ditanam di `RPAChallenge_CDP.xaml` (untuk dibaca atau dicoba manual) |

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

Skrip Python-nya tertanam di workflow dan ditulis ke `%TEMP%` setiap run, jadi tidak
ada file yang perlu disalin. `webview/rpa_challenge_webview.py` adalah salinannya untuk
dicoba manual.

Hanya membuka halaman (untuk dikendalikan sendiri dengan activity OpenRPA, mis.
**Open Application** + selector Windows, padanan Use Application di UiPath):

```bat
python rpa_challenge_webview.py --open-only
```

Jendela berjudul "RPA Challenge" tetap terbuka sampai ditutup. Mode ini tidak butuh
file Excel maupun openpyxl.

Skripnya bisa dicoba langsung tanpa OpenRPA:

```bat
python rpa_challenge_webview.py challenge.xlsx hasil.txt --keep-open
```

Di OpenRPA: Import `RPAChallenge_WebView.xaml`, lalu Play. Alurnya: tulis skrip ke `%TEMP%` →
`StartProcess` menjalankan `python rpa_challenge_webview.py <excel> <file hasil> --url <url>`
dan menunggu selesai (maks. 10 menit) → isi file hasil ditulis ke Output.

Argumen (opsional): `excelfile`, `script` (path skrip lain; kosongkan untuk memakai yang tertanam), `python` (path `python.exe` bila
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


Dipakai bila ekstensi OpenRPA tidak bisa dipasang. Tidak memakai `InvokeCode`, jadi
komponen opsional installer "Generic Scripting support" (OpenRPA.Script) tidak perlu ada.
Yang dipakai hanya activity bawaan (`ReadExcel`, `WriteCSV`, `StartProcess`,
`InvokeMethod`) dan `powershell.exe` bawaan Windows.

Alur:

1. `ReadExcel` → data ditulis ke file tab-separated di `%TEMP%` (`WriteCSV`).
2. Skrip PowerShell yang tertanam di workflow ditulis ke `%TEMP%\rpachallenge_cdp.ps1`
   (`InvokeMethod File.WriteAllText`), lalu dijalankan dengan `StartProcess`
   (`powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ...`).
3. Skrip itu: cek `http://127.0.0.1:9222/json/version`; bila tidak ada yang menjawab,
   menyalakan browser (`browserpath`, atau `chrome`/`msedge`) dengan
   `--remote-debugging-port=9222` dan profil terpisah di `%TEMP%`; membuka tab baru,
   menekan Start, mengisi tiap baris dengan JavaScript pengisi form (cocokkan label,
   cadangan `ng-reflect-name`) dan Submit; menulis hasil ke file.
4. Workflow menulis isi file hasil ke Output.

Menjalankan: Import `RPAChallenge_CDP.xaml`, isi argumen bila perlu, Play.

Argumen tambahan:

| Argumen | Default | Keterangan |
| --- | --- | --- |
| `browser` | `chrome` | `chrome`, `msedge` atau `lightpanda` |
| `browserpath` | kosong | Path lengkap ke exe browser portable, mis. `chrome-headless-shell.exe`; bila diisi, `browser` diabaikan |
| `cdp` | `http://127.0.0.1:9222` | Alamat port debugging |

Hambatan yang mungkin:

- Policy `RemoteDebuggingAllowed = false` memblokir port debugging Chrome/Edge.
- `-ExecutionPolicy Bypass` hanya berlaku untuk proses itu; bila IT mengunci execution
  policy lewat Group Policy, skrip tidak akan jalan dan perlu izin IT.
- Bila Output menulis "No result file", jalankan perintah yang tertera di pesan itu dari
  cmd untuk melihat error PowerShell-nya.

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
  klien yang meniru skrip PowerShell-nya, terhadap tiruan form challenge (10 ronde, field diacak):
  lolos 10/10 ronde di **Lightpanda** (nightly) dan di Chromium headless. Skrip PowerShell-nya
  sendiri belum dijalankan, dan halaman challenge asli (Angular) belum diuji.

- Lolos `validate_xaml.py` (0 error, 0 warning).
- Script isi-form diuji di Chromium terhadap tiruan form challenge dengan urutan field
  diacak: 7 dari 7 field terisi benar dan Submit tertekan sekali.
- Belum dijalankan di OpenRPA pada Windows, dan halaman challenge asli tidak bisa dibuka
  dari lingkungan ini, jadi struktur DOM asli belum dicek langsung. Bila tombol Start atau
  field tidak ditemukan, workflow berhenti dengan pesan error yang jelas.
