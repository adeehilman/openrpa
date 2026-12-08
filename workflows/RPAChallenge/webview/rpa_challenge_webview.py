"""RPA Challenge with Python + pywebview (no admin, no browser extension, no debugging port).

On Windows pywebview shows the page in Microsoft Edge WebView2, which ships with
Windows 10/11, so nothing has to be installed with admin rights:

    python -m pip install --user pywebview openpyxl

Usage:
    python rpa_challenge_webview.py --open-only [--url URL] [--title TITLE]
    python rpa_challenge_webview.py challenge.xlsx [result.txt] [--url URL] [--keep-open]

--open-only only opens the challenge in a window titled "RPA Challenge" and waits until
the window is closed, so another tool (e.g. OpenRPA Open Application + Windows selectors)
can drive the page. No Excel file and no openpyxl are needed in this mode.

Reads the first sheet (row 1 = headers), opens the challenge, presses Start, fills the
seven fields of every row by matching each input's label to the Excel header, presses
Submit, and writes the result message to result.txt (and stdout). Exit code 0 = done,
1 = failed (the error is written to result.txt).
"""
import argparse
import json
import sys
import time

READY_JS = ("document.readyState === 'complete' && Array.prototype.some.call(document.querySelectorAll('button'), "
            "function(b){ return (b.textContent || '').trim().toLowerCase() === 'start'; })")
START_JS = ("(function(){ var b = Array.prototype.filter.call(document.querySelectorAll('button'), "
            "function(x){ return (x.textContent || '').trim().toLowerCase() === 'start'; }); "
            "if (b.length) { b[0].click(); return true; } return false; })()")
# Called with one object: { firstname: ..., lastname: ..., companyname: ..., roleincompany: ...,
# address: ..., email: ..., phonenumber: ... } (Excel headers, lower case, letters only).
FILL_FN = ("(function(d){ d.role = d.roleincompany; d.phone = d.phonenumber; var n = 0; "
           "var inputs = document.querySelectorAll('form input'); "
           "for (var i = 0; i < inputs.length; i++) { var el = inputs[i]; if (el.type === 'submit') continue; "
           "var lab = el.parentElement ? el.parentElement.textContent : ''; "
           "var key = (lab || '').toLowerCase().replace(/[^a-z]/g, ''); "
           "var alt = (el.getAttribute('ng-reflect-name') || '').toLowerCase().replace(/^label/, ''); "
           "var v = d[key]; if (v === undefined) { v = d[alt]; } "
           "if (v !== undefined) { el.value = v; el.dispatchEvent(new Event('input', { bubbles: true })); n++; } } "
           "var btn = document.querySelector('input[type=submit]'); if (btn) { btn.click(); } return n; })")
RESULT_JS = ("(function(){ var m = document.querySelector('.message2') || document.querySelector('.congratulations'); "
             "return (m && m.textContent.trim()) ? m.textContent.trim() : "
             "document.body.textContent.replace(/\\s+/g, ' ').substring(0, 400); })()")


def key_of(header):
    return "".join(ch for ch in str(header).lower() if ch.isalpha())


def cell_text(value):
    if value is None:
        return ""
    if isinstance(value, float) and value.is_integer():
        value = int(value)  # phone numbers stored as numbers
    return str(value).strip()


def read_rows(path):
    import openpyxl
    sheet = openpyxl.load_workbook(path, read_only=True, data_only=True).worksheets[0]
    rows = sheet.iter_rows(values_only=True)
    headers = [key_of(h) for h in next(rows)]
    data = []
    for row in rows:
        if not row or row[0] is None or str(row[0]).strip() == "":
            continue
        data.append({h: cell_text(v) for h, v in zip(headers, row) if h})
    return data


def run(window, rows, outcome, keep_open):
    try:
        ready = False
        for _ in range(120):
            try:
                if window.evaluate_js(READY_JS) is True:
                    ready = True
                    break
            except Exception:
                pass  # page still loading
            time.sleep(0.5)
        if not ready:
            raise RuntimeError("The challenge page did not load (no Start button after 60 s)")
        if window.evaluate_js(START_JS) is not True:
            raise RuntimeError("Start button not found")
        time.sleep(0.3)
        for number, row in enumerate(rows, 1):
            filled = window.evaluate_js(FILL_FN + "(" + json.dumps(row) + ")")
            if filled != 7:
                raise RuntimeError("Round %d: only %s of 7 fields filled" % (number, filled))
            outcome["rounds"] = number
            time.sleep(0.2)
        time.sleep(1)
        outcome["message"] = window.evaluate_js(RESULT_JS) or ""
        outcome["ok"] = True
    except Exception as e:  # reported through the result file
        outcome["message"] = "ERROR: %s" % e
    finally:
        if not keep_open:
            time.sleep(2)
            window.destroy()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("excel", nargs="?")
    ap.add_argument("result", nargs="?")
    ap.add_argument("--url", default="https://rpachallenge.azurewebsites.net/")
    ap.add_argument("--title", default="RPA Challenge", help="window title")
    ap.add_argument("--keep-open", action="store_true", help="leave the window open at the end")
    ap.add_argument("--open-only", action="store_true",
                    help="only open the page and wait until the window is closed")
    args = ap.parse_args()

    if args.open_only:
        import webview
        webview.create_window(args.title, args.url, width=1280, height=900)
        webview.start()
        return
    if not args.excel:
        ap.error("give the Excel file, or use --open-only")

    outcome = {"ok": False, "rounds": 0, "message": ""}
    try:
        rows = read_rows(args.excel)
        import webview
        window = webview.create_window(args.title, args.url, width=1280, height=900)
        webview.start(run, (window, rows, outcome, args.keep_open))
    except Exception as e:
        outcome["message"] = "ERROR: %s" % e
    text = "%d rounds submitted. %s" % (outcome["rounds"], outcome["message"])
    print(text)
    if args.result:
        with open(args.result, "w", encoding="utf-8") as f:
            f.write(text)
    sys.exit(0 if outcome["ok"] else 1)


if __name__ == "__main__":
    main()
