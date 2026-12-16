# Panduan: membuat activity OpenRPA sendiri (untuk developer RPA)

Tidak perlu Visual Studio, tidak perlu membuka kode OpenRPA. Yang dibutuhkan: browser, akun claude.ai, akun portal, dan OpenRPA di PC.

## Sekali saja

1. Di claude.ai: **Settings → Capabilities → Skills → Upload skill**, pilih `openrpa-activity-builder-skill.zip` (dari GitHub Release terbaru, atau dari PIC). Aktifkan.
   Bila paket claude.ai tidak punya Skills: buat **Project**, unggah isi folder skill (`SKILL.md`, `references/api.md`, `references/examples.md`) sebagai project knowledge.
2. Minta akun portal ke admin, lalu buka `http://<server>:5080`.

## Setiap membuat atau mengubah activity

1. **Chat di claude.ai**, misalnya:
   > Buatkan activity HTTP Request mirip UiPath di paket Company.Activities.Http: method, URL, header, body JSON, timeout, output status code dan response.
2. Claude memberi **zip**. Jangan diubah, langsung ke langkah 3.
3. **Portal → Upload & build** zip itu. Versi boleh dikosongkan (otomatis).
4. Tunggu status:
   - **siap publish** ✅ → lanjut langkah 5.
   - **gagal** ❌ → salin isi **Log build**, tempel ke chat Claude: "build gagal, ini lognya". Dapat zip baru → kembali ke langkah 3.
   - **ditahan** ⚠️ → versi ini menghapus/mengganti properti versi lama. Tempel pesan di halaman itu ke Claude.
5. **Tes:** klik **Unduh DLL untuk tes**. Tutup OpenRPA (juga dari tray), salin DLL ke `Documents\OpenRPA\extensions`, buka OpenRPA. Activity ada di toolbox kategori `Company.Activities.<Nama>`. Coba di workflow.
6. Minta satu teman mencoba juga (langkah 5).
7. Klik **Publish ke server paket**.

## Aturan singkat

- Satu paket = satu domain: `Company.Activities.Http`, `Company.Activities.SAPExtra`, `Company.Activities.Excel`.
- Mengubah paket orang lain: pakai nama paket yang sama, minta Claude **menambah**, bukan mengganti.
- Password selalu lewat **Get Credentials** (SecureString), tidak pernah ditulis di workflow.
