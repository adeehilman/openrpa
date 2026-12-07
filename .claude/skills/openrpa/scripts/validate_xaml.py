"""Static checks for OpenRPA workflow XAML (the OpenRPA counterpart of a `uip` validate step).

Usage:
    python3 -I validate_xaml.py [--catalog catalog.json] file.xaml [more.xaml ...]

Checks, against a catalog generated from this repository's source:
  E  activity element whose class does not exist in the namespace/assembly it declares
  E  attribute or property element that the activity does not have
  E  child content on an activity without a content property (e.g. GetMails needs <GetMails.Body>)
  E  password-like argument set to a literal value
  E  malformed XML, or an expression attribute with unbalanced [ ]
  E  System.Data referenced without System.Xml (DataTable expressions fail to compile)
  W  generic activity without x:TypeArguments
  W  InvokeCode without saved namespaces (OpenRPA refuses to run it until the designer saves)
It cannot check VB.NET expressions, selectors or runtime behaviour: open the workflow in the
OpenRPA designer and run it on a Windows robot before trusting it.
Exit code: 1 when any error is found, else 0.
"""
import argparse
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_CATALOG = os.path.join(HERE, "..", "references", "catalog.json")
X_NS = "http://schemas.microsoft.com/winfx/2006/xaml"
SECRET_PROPS = {"password", "unsecurepassword", "readpassword", "writepassword", "sheetpassword"}
# Properties every activity accepts in XAML even if the catalog does not list them.
COMMON_PROPS = {"DisplayName"}


def split_tag(tag):
    if tag.startswith("{"):
        uri, local = tag[1:].split("}", 1)
        return uri, local
    return "", tag


def clr_key(uri):
    m = re.match(r"clr-namespace:([^;]+)(?:;assembly=(.+))?$", uri)
    if not m:
        return None
    return f"{m.group(1)}|{m.group(2) or ''}"


def validate(path, catalog):
    errors, warnings = [], []
    try:
        tree = ET.parse(path)
    except ET.ParseError as ex:
        return [f"XML parse error: {ex}"], []
    root = tree.getroot()
    known_assemblies = {k.split("|", 1)[1] for k in catalog}
    known_namespaces = {k.split("|", 1)[0] for k in catalog}

    for el in root.iter():
        uri, local = split_tag(el.tag)
        key = clr_key(uri)
        if not key:
            continue
        ns, asm = key.split("|", 1)
        if asm not in known_assemblies and ns not in known_namespaces:
            continue  # not an OpenRPA type (System.Data, mscorlib, ...)
        line = f"<{local}>"
        cls, _, prop_el = local.partition(".")
        classes = catalog.get(key)
        if classes is None:
            hint = [k for k in catalog if cls in catalog[k]]
            errors.append(f"{line}: namespace '{ns}' in assembly '{asm}' holds no OpenRPA activities"
                          + (f"; {cls} exists in: {', '.join(sorted(hint))}" if hint else ""))
            continue
        info = classes.get(cls)
        if info is None:
            hint = [k for k in catalog if cls in catalog[k]]
            if hint:
                errors.append(f"{line}: {cls} is not in {key}; it exists in: {', '.join(sorted(hint))}")
            elif prop_el or el.attrib or len(el):
                errors.append(f"{line}: unknown activity {cls} in {key}")
            continue  # a non-activity type (e.g. email) used as a type argument or value
        allowed = set(info["properties"]) | COMMON_PROPS
        if prop_el:
            if prop_el not in allowed:
                errors.append(f"{line}: {cls} has no property '{prop_el}'")
            continue
        for attr, value in el.attrib.items():
            a_uri, a_local = split_tag(attr)
            if a_uri:
                continue  # x:, sap2010:, ... attached or directive attributes
            if a_local not in allowed:
                errors.append(f"{line}: {cls} has no property '{a_local}'")
            if a_local.lower() in SECRET_PROPS and value and value != "{x:Null}" and not value.startswith("["):
                errors.append(f"{line}: {a_local} is a literal; read it from GetCredentials instead")
            if value.startswith("[") and value.count("[") != value.count("]"):
                errors.append(f"{line}: unbalanced brackets in {a_local}=\"{value}\"")
        for child in el:
            c_local = split_tag(child.tag)[1]
            if "." in c_local:
                continue  # property element such as GetMails.Body or GetElement.Variables
            if not info.get("content_property"):
                errors.append(f"{line}: {cls} has no content property, so <{c_local}> must be wrapped in a "
                              f"property element such as <{local}.Body>")
                break
        if info["generic"] and f"{{{X_NS}}}TypeArguments" not in el.attrib:
            warnings.append(f"{line}: generic activity {cls} needs x:TypeArguments")
        if cls == "InvokeCode" and "namespaces" not in el.attrib and \
                not any(split_tag(c.tag)[1] == "InvokeCode.namespaces" for c in el):
            warnings.append(f"{line}: InvokeCode has no saved namespaces; open and save the workflow in "
                            "the OpenRPA designer before running it")

    refs = {(e.text or "").strip().split(",")[0] for e in root.iter() if split_tag(e.tag)[1] == "AssemblyReference"}
    if "System.Data" in refs and "System.Xml" not in refs:
        errors.append("ReferencesForImplementation has System.Data but not System.Xml; VB expressions that "
                      "use DataTable/DataRow then fail to compile (IXmlSerializable lives in System.Xml)")

    return errors, warnings


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--catalog", default=DEFAULT_CATALOG)
    ap.add_argument("files", nargs="+")
    args = ap.parse_args()
    with open(args.catalog, encoding="utf-8") as f:
        catalog = json.load(f)
    failed = False
    for path in args.files:
        errors, warnings = validate(path, catalog)
        status = "FAIL" if errors else "OK"
        print(f"{status} {path} ({len(errors)} errors, {len(warnings)} warnings)")
        for e in errors:
            print(f"  E {e}")
        for w in warnings:
            print(f"  W {w}")
        failed = failed or bool(errors)
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
