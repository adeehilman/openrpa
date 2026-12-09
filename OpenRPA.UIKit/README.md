# OpenRPA.UIKit

Plugin OpenRPA yang menambahkan targeting ala UiPath. Activity-nya muncul di toolbox dalam kategori **OpenRPA.UIKit**.

| Activity | Fungsi |
|---|---|
| **Set Text (Target)** | Mengisi field. Field dicari dengan Strict, lalu Fuzzy, lalu Anchor, mirip *Targeting methods* di UiPath |
| **UIKit Version** | Menampilkan versi plugin yang sedang termuat, untuk membuktikan update sudah masuk |

## Cara kerja Set Text (Target)

1. **Strict selector**: selector OpenRPA biasa. Semua atribut harus cocok.
2. **Fuzzy selector**: semua elemen dengan ControlType yang sama di jendela itu diberi skor kemiripan (AutomationId 35%, Name 35%, ClassName 20%, ControlType 10%). Elemen dengan skor tertinggi di atas `Fuzzy threshold` (default 0.7) yang dipakai.
3. **Anchor**: cari label berdasarkan teksnya (misalnya `工單單號`), lalu ambil field dengan tipe yang sama yang paling dekat di sisi `Right`, `Left`, `Below`, atau `Above`.

Output `Used method` memberi tahu metode mana yang berhasil, dan `Match score` memberi skornya.

## Cara mendapatkan selector

1. Tarik **Get Element** (OpenRPA.Windows) ke designer, lalu rekam field-nya seperti biasa.
2. Buka selector-nya dan copy JSON-nya.
3. Tempel ke properti `Selector` di **Set Text (Target)**. Bungkus dengan tanda kutip VB dan gandakan kutip di dalamnya, atau simpan di variabel.

## Build dan rilis

Setiap push yang mengubah folder ini membuat GitHub Release `uikit-v1.0.<n>` lewat `.github/workflows/release-uikit.yml`. Developer RPA mendapatkannya lewat launcher di `tools/launcher`.

Status: logika di sini belum diuji di Windows. Kode dikompilasi di runner Windows GitHub Actions.
