# RPA Challenge dengan OpenRPA

Project OpenRPA untuk https://rpachallenge.azurewebsites.net/: baca `challenge.xlsx`,
isi form 10 kali (posisi field diacak tiap ronde), lalu catat hasilnya.

## Isi

| File | Fungsi |
| --- | --- |
| `RPAChallenge.rpaproj` | File project untuk Import di OpenRPA |
| `RPAChallenge.xaml` | Workflow utama |

## Alur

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

- Lolos `validate_xaml.py` (0 error, 0 warning).
- Script isi-form diuji di Chromium terhadap tiruan form challenge dengan urutan field
  diacak: 7 dari 7 field terisi benar dan Submit tertekan sekali.
- Belum dijalankan di OpenRPA pada Windows, dan halaman challenge asli tidak bisa dibuka
  dari lingkungan ini, jadi struktur DOM asli belum dicek langsung. Bila tombol Start atau
  field tidak ditemukan, workflow berhenti dengan pesan error yang jelas.
