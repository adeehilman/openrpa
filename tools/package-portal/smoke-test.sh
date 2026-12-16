#!/usr/bin/env bash
# End-to-end test of the portal against a real BaGetter (Docker), run by CI on Linux.
#   smoke-test.sh <sdk folder (extracted OpenRPA.ActivitySDK.zip)>
# Checks: upload + build, unknown files ignored, publish, additive version passes,
# breaking version (property removed) is blocked, two-folder zip is rejected, login required.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
sdk="$(cd "$1" && pwd)"
work="$(mktemp -d)"
FEED=http://127.0.0.1:47811 P=http://127.0.0.1:47812
fail() { echo "FAIL  $*"; exit 1; }
pass() { echo "PASS  $*"; }

if [ -z "${SMOKE_NO_DOCKER:-}" ]; then docker run -d --rm --name smoke-bagetter -p 47811:8080 -e ApiKey=smokekey -e Storage__Type=FileSystem -e Storage__Path=/data \
  -e Database__Type=Sqlite -e "Database__ConnectionString=Data Source=/data/bagetter.db" -e Search__Type=Database \
  bagetter/bagetter:${BAGETTER_VERSION:-1.6.6} >/dev/null; fi
trap 'docker rm -f smoke-bagetter >/dev/null 2>&1 || true; kill $portal_pid 2>/dev/null || true; rm -rf "$work"' EXIT

dotnet build "$here/src" -c Release -o "$work/bin" -nologo -v:q
( cd "$work/bin" && PORTAL_DATA="$work/data" PORTAL_SDK="$sdk" FEED_URL=$FEED FEED_API_KEY=smokekey PORTAL_ADMIN_PASSWORD=smoke123 \
  ASPNETCORE_URLS=$P exec dotnet PackagePortal.dll > "$work/portal.log" 2>&1 ) &
portal_pid=$!
for i in $(seq 60); do curl -sf -m 2 $FEED/v3/index.json >/dev/null && curl -sf -m 2 $P/health >/dev/null && break; sleep 2; done
curl -sf -m 2 $P/health >/dev/null || { cat "$work/portal.log"; fail "portal did not start"; }

code=$(curl -s -o /dev/null -w '%{http_code}' $P/); [ "$code" = 302 ] && pass "login required" || fail "no login redirect ($code)"
curl -s -c "$work/jar" -o /dev/null -d "name=admin&password=smoke123" $P/login

mkzip() { python3 - "$@" <<'PY'
import sys, zipfile, re
out, mode, src = sys.argv[1], sys.argv[2], sys.argv[3]
s = open(src).read()
if mode == "add":
    s = s.replace("public InArgument<TimeSpan> Timeout { get; set; }", "public InArgument<TimeSpan> Timeout { get; set; }\n        [Category(\"Options\")]\n        public InArgument<int> Retry { get; set; }")
if mode == "break":
    s = s.replace("[Category(\"Options\")]\n        public InArgument<TimeSpan> Timeout { get; set; }", "")
    s = s.replace("var timeout = Timeout.Get(context);", "var timeout = TimeSpan.FromSeconds(30);")
    s = s.replace("Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(30));", "")
with zipfile.ZipFile(out, "w") as z:
    z.writestr("Company.Activities.Http/HttpRequest.cs", s)
    z.writestr("Company.Activities.Http/evil.targets", "<Project/>")
PY
}
upload() { curl -s -b "$work/jar" -o /dev/null -w '%{redirect_url}' -F "zip=@$1" $P/upload | sed 's#.*/builds/##'; }
wait_build() { for i in $(seq 90); do s=$(python3 -c "import json;print(json.load(open('$work/data/builds/$1/build.json'))['Status'])"); case $s in ready|failed|blocked|published) echo $s; return;; esac; sleep 2; done; echo timeout; }
field() { python3 -c "import json;b=json.load(open('$work/data/builds/$1/build.json'));print(b['$2'])"; }
sample="$sdk/samples/Company.Activities.Http/HttpRequest.cs"

mkzip "$work/v1.zip" same "$sample"; b1=$(upload "$work/v1.zip"); s=$(wait_build $b1)
[ "$s" = ready ] && pass "v1 built ($(field $b1 Version), activities $(field $b1 Activities))" || { cat "$work/data/builds/$b1/build.log"; fail "v1 status $s"; }
grep -q "Diabaikan: Company.Activities.Http/evil.targets" "$work/data/builds/$b1/build.log" && pass "non-.cs file ignored" || fail "evil.targets not ignored"
curl -s -b "$work/jar" -o /dev/null -X POST $P/builds/$b1/publish
[ "$(field $b1 Status)" = published ] && pass "v1 published" || fail "publish: $(field $b1 Message)"
curl -s "$FEED/v3/search?take=5" | grep -q '"Company.Activities.Http"' && pass "package visible on the feed" || fail "not on feed"

mkzip "$work/add.zip" add "$sample"; b2=$(upload "$work/add.zip"); s=$(wait_build $b2)
[ "$s" = ready ] && [ "$(field $b2 Version)" = 1.0.1 ] && pass "additive version allowed (1.0.1, added: $(field $b2 Added))" || fail "additive: $s $(field $b2 Message)"

mkzip "$work/break.zip" break "$sample"; b3=$(upload "$work/break.zip"); s=$(wait_build $b3)
[ "$s" = blocked ] && pass "breaking version blocked ($(field $b3 Breaking))" || fail "breaking: $s"

python3 -c "import zipfile;z=zipfile.ZipFile('$work/two.zip','w');z.writestr('Company.A.X/a.cs','class A{}');z.writestr('Company.B.Y/b.cs','class B{}')"
b4=$(upload "$work/two.zip"); s=$(wait_build $b4)
[ "$s" = failed ] && pass "two-folder zip rejected" || fail "two-folder: $s"
echo "All portal checks passed"
