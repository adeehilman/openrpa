"""Print markdown tables of OpenRPA activities and their arguments, grouped by XAML namespace.

Usage: python3 -I gen_activities.py <repo root>
Reads <Module>/Activities/**/*.cs (designers excluded). Argument types are shown as declared.
"""
import glob
import os
import re
import sys

PAT = re.compile(r'(In|Out|InOut)Argument<(.+?)>\s+(\w+)\s*\{')
CLS = re.compile(r'public\s+(?:sealed\s+)?class\s+(\w+)(?:<\w+>)?\s*:\s*([\w<>\.]+)')
NS = re.compile(r'^\s*namespace\s+([\w\.]+)', re.M)


def assembly_of(module_dir):
    projs = glob.glob(os.path.join(module_dir, "*.csproj"))
    if not projs:
        return os.path.basename(module_dir)
    txt = open(projs[0], encoding="utf-8-sig", errors="ignore").read()
    m = re.search(r'<AssemblyName>([^<]+)</AssemblyName>', txt)
    return m.group(1) if m else os.path.splitext(os.path.basename(projs[0]))[0]


def main(root):
    groups = {}
    for module_dir in sorted(glob.glob(os.path.join(root, "OpenRPA*"))):
        asm = assembly_of(module_dir)
        for f in sorted(glob.glob(os.path.join(module_dir, "Activities", "**", "*.cs"), recursive=True)):
            if "Designer" in os.path.basename(f):
                continue
            s = open(f, encoding="utf-8-sig", errors="ignore").read()
            c = CLS.search(s)
            ns = NS.search(s)
            if not c or not ns or not re.search(r'Activity|Breakable|ActivityOf', c.group(2)):
                continue
            args = []
            for d, t, n in PAT.findall(s):
                t = t.split('.')[-1]
                a = f"{n} ({t})" if d == "In" else f"{n} ({d.lower()} {t})"
                if a not in args:
                    args.append(a)
            groups.setdefault((ns.group(1), asm), []).append(f"| {c.group(1)} | {', '.join(args) or '-'} |")
    for (ns, asm), rows in sorted(groups.items()):
        print(f"\n## {ns} (assembly {asm})\n")
        print(f"`xmlns:p=\"clr-namespace:{ns};assembly={asm}\"`\n")
        print("| Activity | Arguments |\n| --- | --- |")
        print("\n".join(rows))


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "."))
