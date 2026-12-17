"""Wrap a ready DLL into an activity .nupkg (lib/net462/<dll>), e.g. OpenRPA.UIKit for the company
package server.   python3 make-nupkg.py <id> <version> <dll> <output folder> [description]"""
import os
import sys
import zipfile
from xml.sax.saxutils import escape

pid, version, dll, out = sys.argv[1:5]
description = sys.argv[5] if len(sys.argv) > 5 else "OpenRPA activity package " + pid
os.makedirs(out, exist_ok=True)
target = os.path.join(out, "%s.%s.nupkg" % (pid, version))
nuspec = ('<?xml version="1.0" encoding="utf-8"?>\n'
          '<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata>'
          '<id>%s</id><version>%s</version><authors>RPA team</authors><description>%s</description>'
          '<tags>OpenRPA activities</tags><dependencies><group targetFramework=".NETFramework4.6.2" /></dependencies>'
          '</metadata></package>') % (escape(pid), escape(version), escape(description))
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr(pid + ".nuspec", nuspec)
    z.write(dll, "lib/net462/" + os.path.basename(dll))
    z.writestr("[Content_Types].xml", '<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml" /><Default Extension="nuspec" ContentType="application/octet" /><Default Extension="dll" ContentType="application/octet" /></Types>')
    z.writestr("_rels/.rels", '<?xml version="1.0" encoding="utf-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Type="http://schemas.microsoft.com/packaging/2010/07/manifest" Target="/%s.nuspec" Id="R1" /></Relationships>' % pid)
print(target)
