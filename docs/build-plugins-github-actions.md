# Build plugin OpenRPA lewat GitHub Actions (tanpa admin)

Workflow: `.github/workflows/build-windows.yml`. GitHub mem-build di runner Windows
miliknya, jadi PC tidak perlu Visual Studio atau hak admin.

## Kapan jalan

- Otomatis setiap push ke branch `claude/**`, `master` atau `main`, kecuali push yang
  hanya mengubah `workflows/`, `.claude/`, `docs/` atau file `.md`.
- Manual: tab **Actions** → **Build OpenRPA (Windows)** → **Run workflow**. Centang
  "Also build the full OpenRPA application" untuk ikut mem-build aplikasi OpenRPA utuh.

## Mengambil hasil build

1. Buka tab **Actions** di repo, pilih run terbaru yang hijau.
2. Di bagian **Artifacts**, unduh zip plugin (mis. `OpenRPA.Script`).
3. Ringkasan run (Summary) menampilkan daftar DLL dan versinya.

## Memasang plugin (tanpa admin)

OpenRPA memuat semua DLL di folder per-user ini saat start:

- `%USERPROFILE%\Documents\OpenRPA\extensions\`
- atau `%APPDATA%\OpenRPA\extensions\` bila `settings.json` OpenRPA ada di
  `%APPDATA%\OpenRPA`.

Langkah:

1. Tutup OpenRPA.
2. Buat folder `extensions` bila belum ada.
3. Salin DLL plugin ke sana. Salin hanya DLL yang **belum ada** di folder instalasi
   OpenRPA (biasanya `C:\Program Files\OpenRPA`). DLL inti seperti
   `OpenRPA.Interfaces.dll`, `OpenRPA.dll`, `Newtonsoft.Json.dll` jangan ditimpa.
4. Buka OpenRPA, cek grup plugin baru muncul di Toolbox.

## Kecocokan versi

Plugin di-build dari kode di repo ini (OpenRPA 1.4.57.x, OpenRPA.Interfaces 1.0.56).
Bila versi OpenRPA yang terpasang berbeda jauh, plugin bisa gagal dimuat. Cek versi
terpasang lewat Properties → Details pada `OpenRPA.exe`.

## Menambah plugin baru

Tambahkan nama project ke `matrix.project` di workflow, mis.
`project: [OpenRPA.Script, OpenRPA.Anchor]`.
