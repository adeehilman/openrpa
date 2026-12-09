#!/usr/bin/env python3
"""Helper kecil (stdlib saja) untuk API resmi OpenFlow/OpenCore.

Alur yang sama dengan web UI:
  1. POST /local (form login provider "Local") -> cookie sesi
  2. GET  /jwt                                  -> JWT user
  3. POST /api/v2  {command, data}  Bearer JWT  -> perintah protokol OpenIAP (query, insertone, updateone)

Kredensial dibaca dari ../.env (tidak pernah dicetak).

Pemakaian (dari folder openflow-poc):
  python3 -I tools/ofapi.py setup-poc        # buat role rpa-developers/rpa-users + user dev1/user1 (idempotent)
  python3 -I tools/ofapi.py verify           # login sebagai dev1 & user1, tampilkan role-nya
  python3 -I tools/ofapi.py list             # daftar user & role
  python3 -I tools/ofapi.py set-password <username> <ENV_VAR_NAMA>
        # set password user dari variabel di .env (perlu password admin yang masih valid)
"""
import http.cookiejar
import json
import os
import sys
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)


def load_env(path=os.path.join(ROOT, ".env")):
    env = {}
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            k, v = line.split("=", 1)
            env[k.strip()] = v.strip()
    return env


ENV = load_env()
BASE = os.environ.get("OPENFLOW_LOCAL_URL", "http://127.0.0.1:%s" % ENV.get("HTTP_PORT", "8480"))


def login(username, password):
    """Login lewat form Local provider, kembalikan (jwt, user-dict)."""
    jar = http.cookiejar.CookieJar()
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
    opener.open(BASE + "/login").read()
    body = urllib.parse.urlencode({"username": username, "password": password}).encode()
    opener.open(BASE + "/local", data=body).read()
    raw = opener.open(BASE + "/jwt").read()
    d = json.loads(raw or b"{}")
    if not d.get("jwt"):
        raise SystemExit("Login gagal untuk %s" % username)
    return d["jwt"], d.get("user") or {}


def _pb_field1_string(buf):
    """Ambil field #1 (string) dari pesan protobuf (QueryResponse/InsertOneResponse/ErrorResponse)."""
    i = 0
    while i < len(buf):
        tag = buf[i]; i += 1
        field, wtype = tag >> 3, tag & 7
        if wtype == 2:
            ln = shift = 0
            while True:
                b = buf[i]; i += 1
                ln |= (b & 0x7F) << shift; shift += 7
                if b < 0x80:
                    break
            val = bytes(buf[i:i + ln]); i += ln
            if field == 1:
                return val.decode("utf-8")
        elif wtype == 0:
            while buf[i] >= 0x80:
                i += 1
            i += 1
        else:
            break
    return ""


def call(jwt, command, data):
    payload = json.dumps({"command": command, "data": json.dumps(data)}).encode()
    req = urllib.request.Request(BASE + "/api/v2", data=payload, method="POST", headers={
        "Content-Type": "application/json", "Authorization": "Bearer " + jwt})
    resp = json.loads(urllib.request.urlopen(req).read())
    any_ = resp.get("data") or {}
    value = any_.get("value") or {}
    buf = value.get("data") if isinstance(value, dict) else None
    text = _pb_field1_string(buf or [])
    if resp.get("command") == "error":
        raise RuntimeError("%s gagal: %s" % (command, text))
    return json.loads(text) if text[:1] in "[{" else text


def query(jwt, q, projection=None, top=100):
    data = {"collectionname": "users", "query": json.dumps(q), "top": top}
    if projection:
        data["projection"] = json.dumps(projection)
    return call(jwt, "query", data)


def find_one(jwt, q):
    r = query(jwt, q, top=1)
    return r[0] if r else None


def ensure_user(jwt, username, password):
    u = find_one(jwt, {"_type": "user", "username": username})
    if u:
        print("  user %-14s sudah ada (%s)" % (username, u["_id"]))
        return u
    u = call(jwt, "insertone", {"collectionname": "users", "item": json.dumps(
        {"_type": "user", "name": username, "username": username, "newpassword": password})})
    print("  user %-14s dibuat     (%s)" % (username, u["_id"]))
    return u


def ensure_role(jwt, name, members):
    r = find_one(jwt, {"_type": "role", "name": name})
    want = [{"_id": m["_id"], "name": m["name"]} for m in members]
    if not r:
        r = call(jwt, "insertone", {"collectionname": "users", "item": json.dumps(
            {"_type": "role", "name": name, "rparole": False, "members": want})})
        print("  role %-14s dibuat     (%s)" % (name, r["_id"]))
        return r
    have = {m["_id"] for m in (r.get("members") or [])}
    missing = [m for m in want if m["_id"] not in have]
    if missing:
        r["members"] = (r.get("members") or []) + missing
        r = call(jwt, "updateone", {"collectionname": "users", "item": json.dumps(r)})
        print("  role %-14s ditambah anggota: %s" % (name, ", ".join(m["name"] for m in missing)))
    else:
        print("  role %-14s sudah ada, anggota lengkap" % name)
    return r


def admin_jwt():
    return login(ENV["POC_ADMIN_USER"], ENV["POC_ADMIN_PASS"])[0]


def cmd_setup_poc():
    jwt = admin_jwt()
    dev1 = ensure_user(jwt, ENV["POC_DEV1_USER"], ENV["POC_DEV1_PASS"])
    user1 = ensure_user(jwt, ENV["POC_USER1_USER"], ENV["POC_USER1_PASS"])
    ensure_role(jwt, "rpa-developers", [dev1])
    ensure_role(jwt, "rpa-users", [user1])


def cmd_verify():
    for u, p in (("POC_ADMIN_USER", "POC_ADMIN_PASS"), ("POC_DEV1_USER", "POC_DEV1_PASS"),
                 ("POC_USER1_USER", "POC_USER1_PASS")):
        jwt, user = login(ENV[u], ENV[p])
        roles = sorted(r.get("name") for r in user.get("roles", []))
        print("  login OK  %-10s roles=%s" % (ENV[u], roles))


def cmd_list():
    jwt = admin_jwt()
    for t in ("user", "role"):
        rows = query(jwt, {"_type": t}, projection={"name": 1, "members": 1}, top=200)
        print("%ss:" % t)
        for r in rows:
            mem = ", ".join(m.get("name", "?") for m in (r.get("members") or [])) if t == "role" else ""
            print("  %-28s %s" % (r.get("name"), ("[" + mem + "]") if mem else ""))


def cmd_set_password(username, envvar):
    jwt = admin_jwt()
    u = find_one(jwt, {"_type": "user", "username": username})
    if not u:
        raise SystemExit("user %s tidak ditemukan" % username)
    u["newpassword"] = ENV[envvar]
    call(jwt, "updateone", {"collectionname": "users", "item": json.dumps(u)})
    print("password %s diganti (nilai dari .env:%s)" % (username, envvar))


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[:1] == ["setup-poc"]:
        cmd_setup_poc()
    elif a[:1] == ["verify"]:
        cmd_verify()
    elif a[:1] == ["list"]:
        cmd_list()
    elif a[:1] == ["set-password"] and len(a) == 3:
        cmd_set_password(a[1], a[2])
    else:
        print(__doc__)
        sys.exit(2)
