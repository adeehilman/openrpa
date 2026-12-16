# RPA Package Portal

Web untuk developer RPA: **upload zip dari AI → build otomatis → cek → unduh DLL untuk tes → publish**. Tiruan "Publish library" ke Orchestrator di UiPath, berjalan di server kantor.

| Bagian | Isi |
|---|---|
| `portal` | Web (ASP.NET Core 8), build paket dengan Activity SDK di Linux |
| `packages` | Server paket NuGet (BaGetter). Juga punya halaman web untuk melihat paket |

## Yang dilakukan portal untuk setiap upload

1. Ambil **hanya** file `.cs` (dan `README.md`) dari zip. Zip harus berisi **satu folder** bernama seperti `Company.Activities.Http`. File lain (proyek, skrip, `.targets`) diabaikan; portal memakai `Package.csproj` miliknya sendiri.
2. Tentukan versi: diisi, atau otomatis versi terakhir + 1 (mis. 1.0.3 → 1.0.4).
3. Build dengan `build.sh` dari SDK → `.nupkg`. Log tampil di halaman build.
4. Cek: ada activity di dalamnya, dan **tidak ada class/properti yang dihapus atau diganti** dibanding versi sebelumnya di server paket. Kalau ada, build **ditahan** (workflow lama akan rusak).
5. Tombol **Unduh DLL untuk tes** dan **Publish ke server paket**.

Build tidak menjalankan kode dari zip (hanya kompilasi C#), dan paket NuGet yang dibutuhkan sudah ada di image, jadi build tidak perlu internet.

## Pasang di server

```bash
cd tools/package-portal
cp .env.example .env && chmod 600 .env        # isi FEED_API_KEY (acak, panjang) dan PORTAL_ADMIN_PASSWORD
./update-sdk.sh /path/OpenRPA.ActivitySDK.zip  # dari GitHub Release atau build internal
docker compose up -d --build
```

- Portal: `http://<server>:5080` (login `admin` + `PORTAL_ADMIN_PASSWORD`).
- Server paket: `http://<server>:5000` (lihat daftar paket; feed NuGet `http://<server>:5000/v3/index.json`).
- Tambah user: `docker compose exec portal dotnet PackagePortal.dll adduser kevin '<password>'`.
- Backup: volume `rpa-packages_packages_data` (paket) dan `rpa-packages_portal_data` (user, riwayat build).
- SDK baru (versi OpenRPA/UIKit baru): `./update-sdk.sh <zip>`, tanpa restart.
- Untuk jaringan tanpa internet: build image di mesin yang punya internet, lalu `docker save` / `docker load`.

## Uji otomatis

`smoke-test.sh <folder SDK>` menjalankan BaGetter (Docker) + portal lalu menguji: login wajib, build, file asing diabaikan, publish, versi yang menambah properti lolos, versi yang menghapus properti ditahan, zip dua folder ditolak. Dijalankan CI di setiap perubahan.

## Belum ada (tahap berikutnya)

- Set **pilot/stable** untuk robot dan promote/rollback (lihat `docs/package-platform/PLAN.md` tahap 6).
- Package Manager di PC (tahap 5).
