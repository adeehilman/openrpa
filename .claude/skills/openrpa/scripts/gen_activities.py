import re, glob, sys, os
os.chdir(sys.argv[1])
mods = ["OpenRPA", "OpenRPA.Windows", "OpenRPA.NM", "OpenRPA.IE", "OpenRPA.SAP", "OpenRPA.Office",
        "OpenRPA.Utilities", "OpenRPA.Script", "OpenRPA.WorkItems", "OpenRPA.Image", "OpenRPA.Java",
        "OpenRPA.TerminalEmulator", "OpenRPA.Forms", "OpenRPA.Database", "OpenRPA.FileWatcher",
        "OpenRPA.AviRecorder", "OpenRPA.MSSpeech", "OpenRPA.Elis.Rossum", "OpenRPA.PDPlugin"]
pat = re.compile(r'(In|Out|InOut)Argument<(.+?)>\s+(\w+)\s*\{')
cls = re.compile(r'public\s+(?:sealed\s+)?class\s+(\w+)(?:<\w+>)?\s*:\s*([\w<>\.]+)')
for m in mods:
    files = sorted(f for f in glob.glob(m + "/Activities/*.cs") if "Designer" not in f)
    rows = []
    for f in files:
        s = open(f, encoding="utf-8-sig", errors="ignore").read()
        c = cls.search(s)
        if not c:
            continue
        if not re.search(r'Activity|Breakable|ActivityOf', c.group(2)):
            continue
        args = []
        for d, t, n in pat.findall(s):
            t = t.split('.')[-1]
            a = f"{n} ({t})" if d == "In" else f"{n} ({d.lower()} {t})"
            if a not in args:
                args.append(a)
        rows.append(f"| {c.group(1)} | {', '.join(args) or '-'} |")
    if rows:
        print(f"\n## {m}\n\n| Activity | Arguments |\n| --- | --- |")
        print("\n".join(rows))
