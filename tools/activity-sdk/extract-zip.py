"""Extract a zip made on Windows (entry names may use backslashes) into a folder, safely.
   python3 extract-zip.py <zip> <target folder>"""
import os
import sys
import zipfile

src, target = sys.argv[1], os.path.abspath(sys.argv[2])
os.makedirs(target, exist_ok=True)
with zipfile.ZipFile(src) as z:
    for info in z.infolist():
        name = info.filename.replace("\\", "/")
        if name.endswith("/"):
            continue
        dest = os.path.abspath(os.path.join(target, *[p for p in name.split("/") if p not in ("", ".", "..")]))
        if not dest.startswith(target + os.sep):
            continue
        os.makedirs(os.path.dirname(dest), exist_ok=True)
        data = z.read(info)
        if dest.endswith(".sh"):
            data = data.replace(b"\r\n", b"\n")  # packed on Windows
        with open(dest, "wb") as w:
            w.write(data)
print("extracted", src, "->", target)
