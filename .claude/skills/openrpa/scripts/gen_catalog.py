"""Build a machine-readable catalog of OpenRPA activities from this repository's source.

Usage: python3 -I gen_catalog.py <repo root> > catalog.json

For every public, non-abstract activity class in <Module>/Activities/*.cs it records the
XAML namespace key ("clr-namespace|assembly"), whether it is generic, and every public
settable property, including those inherited from base classes defined in the repo.
The output is read by validate_xaml.py.
"""
import glob
import json
import os
import re
import sys

WF_BASES = {
    "Activity": ["DisplayName"],
    "CodeActivity": ["DisplayName"],
    "NativeActivity": ["DisplayName"],
    "AsyncCodeActivity": ["DisplayName"],
    "Activity`1": ["DisplayName", "Result"],
    "CodeActivity`1": ["DisplayName", "Result"],
    "NativeActivity`1": ["DisplayName", "Result"],
    "AsyncCodeActivity`1": ["DisplayName", "Result"],
}

CLASS_RE = re.compile(
    r'(?P<mods>(?:\b(?:public|internal|abstract|sealed|static|partial)\s+)*)class\s+(?P<name>\w+)'
    r'(?P<gen><[^>{]+>)?\s*(?::\s*(?P<bases>[^{]+))?\{')
PROP_RE = re.compile(
    r'public\s+(?:new\s+|virtual\s+|override\s+)*(?P<type>[\w\.]+(?:<[^;{}()=]*?>)?(?:\[\])?\??)\s+'
    r'(?P<name>\w+)\s*\{\s*(?:\[[^\]]*\]\s*)?get')
NS_RE = re.compile(r'^\s*namespace\s+([\w\.]+)', re.M)


def strip_comments(s):
    s = re.sub(r'/\*.*?\*/', '', s, flags=re.S)
    return re.sub(r'//[^\n]*', '', s)


def assembly_of(path, root):
    rel = os.path.relpath(path, root).split(os.sep)[0]
    projs = glob.glob(os.path.join(root, rel, "*.csproj"))
    if not projs:
        return rel
    txt = open(projs[0], encoding="utf-8-sig", errors="ignore").read()
    m = re.search(r'<AssemblyName>([^<]+)</AssemblyName>', txt)
    return m.group(1) if m else os.path.splitext(os.path.basename(projs[0]))[0]


def main(root):
    classes = {}
    for f in glob.glob(os.path.join(root, "OpenRPA*", "**", "*.cs"), recursive=True):
        if os.sep + "obj" + os.sep in f or os.sep + "bin" + os.sep in f:
            continue
        src = strip_comments(open(f, encoding="utf-8-sig", errors="ignore").read())
        ns_m = NS_RE.search(src)
        ns = ns_m.group(1) if ns_m else ""
        decls = list(CLASS_RE.finditer(src))
        for i, d in enumerate(decls):
            end = decls[i + 1].start() if i + 1 < len(decls) else len(src)
            prev_end = decls[i - 1].end() if i else 0
            attrs = src[prev_end:d.start()]
            cp = re.findall(r'ContentProperty\(\s*"(\w+)"\s*\)', attrs)
            body = src[d.end():end]
            bases = [b.strip() for b in re.split(r',(?![^<]*>)', d.group("bases") or "") if b.strip()]
            base = bases[0] if bases else ""
            base_name = re.sub(r'<.*>', '', base).split('.')[-1]
            if '<' in base:
                base_name += "`1"
            props = sorted(set(m.group("name") for m in PROP_RE.finditer(body)))
            key = (ns, d.group("name"))
            info = {
                "ns": ns, "assembly": assembly_of(f, root), "file": os.path.relpath(f, root).replace(os.sep, "/"),
                "base": base_name, "props": props, "abstract": "abstract" in d.group("mods"),
                "public": "public" in d.group("mods"), "generic": bool(d.group("gen")),
                "content": cp[-1] if cp else None,
            }
            classes[key] = info

    by_name = {}
    for (ns, name), c in classes.items():
        by_name.setdefault(name, []).append((ns, c))

    def lookup(name, ns):
        cands = by_name.get(name, [])
        for cns, c in cands:  # same namespace first, then a parent namespace, then any
            if cns == ns:
                return (cns, name), c
        for cns, c in cands:
            if ns.startswith(cns):
                return (cns, name), c
        return ((cands[0][0], name), cands[0][1]) if cands else (None, None)

    def resolve(key, c, seen=()):
        """Return (properties, is_activity, content_property) including base classes."""
        base = c["base"]
        if base in WF_BASES:
            return set(WF_BASES[base]) | set(c["props"]), True, c["content"]
        bkey, bc = lookup(base.replace("`1", ""), key[0])
        if not bc or bkey in seen:
            return set(c["props"]), False, c["content"]
        props, ok, content = resolve(bkey, bc, seen + (key,))
        return props | set(c["props"]), ok, c["content"] or content

    catalog = {}
    for (ns, name), c in classes.items():
        if "/Activities/" not in c["file"] or c["file"].endswith("Designer.xaml.cs"):
            continue
        if c["abstract"] or not c["public"]:
            continue
        props, is_activity, content = resolve((ns, name), c)
        if not is_activity:
            continue
        key = f'{c["ns"]}|{c["assembly"]}'
        catalog.setdefault(key, {})[name] = {
            "generic": c["generic"], "content_property": content,
            "properties": sorted(props), "source": c["file"]}
    json.dump(catalog, sys.stdout, indent=1, sort_keys=True)
    sys.stdout.write("\n")


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "."))
