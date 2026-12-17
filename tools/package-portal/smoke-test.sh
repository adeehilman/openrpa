#!/usr/bin/env bash
# End-to-end test of the portal against a real BaGetter (Docker), run by CI on Linux.
#   smoke-test.sh <sdk folder (extracted OpenRPA.ActivitySDK.zip)> [OpenRPA.UIKit.<v>.nupkg]
# Checks: upload + build, unknown files ignored, publish, additive version passes,
# breaking version (property removed) is blocked, two-folder zip is rejected, login required.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
sdk="$(cd "$1" && pwd)"
uikit="${2:-}"
repo="$(cd "$here/../.." && pwd)"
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
# ---- Robot sets (pilot/stable) and the PC side (RpaPackages.psm1 with PowerShell) ----
post() { curl -s -b "$work/jar" -o "$work/last.html" -w '%{http_code}' -X POST "$@"; }
curl -s -b "$work/jar" -o /dev/null -X POST $P/builds/$b2/publish
[ "$(field $b2 Status)" = published ] && pass "v1.0.1 published" || fail "publish 1.0.1: $(field $b2 Message)"
[ "$(post $P/builds/$b1/pilot)" = 302 ] && pass "1.0.0 added to pilot" || fail "pilot add: $(cat $work/last.html | head -c 400)"
[ "$(post $P/sets/promote)" = 302 ] && pass "pilot promoted to stable" || fail "promote"
[ "$(post $P/builds/$b2/pilot)" = 302 ] && pass "1.0.1 added to pilot" || fail "pilot add 1.0.1"
if [ -n "$uikit" ]; then
  b5=$(curl -s -b "$work/jar" -o /dev/null -w '%{redirect_url}' -F "nupkg=@$uikit" $P/import | sed 's#.*/builds/##'); s=$(wait_build $b5)
  [ "$s" = ready ] && pass "UIKit nupkg imported ($(field $b5 PackageId) $(field $b5 Version), $(python3 -c "import json;print(len(json.load(open('$work/data/builds/$b5/build.json'))['Activities']))") activities)" || { cat "$work/data/builds/$b5/build.log"; fail "import: $s"; }
  curl -s -b "$work/jar" -o /dev/null -X POST $P/builds/$b5/publish
  [ "$(post $P/builds/$b5/pilot)" = 302 ] && pass "UIKit added to pilot" || fail "UIKit pilot"
fi
curl -s -b "$work/jar" $P/sets | grep -q "RPA.Set.Pilot" && pass "sets page lists RPA.Set.Pilot" || fail "sets page"

psh() { pwsh -NoProfile -NonInteractive -Command "\$ErrorActionPreference='Stop'; Import-Module '$repo/tools/launcher/RpaPackages.psm1'; $1"; }
psync() { psh "Sync-RpaSet -Feed '$FEED' -Channel '$1' -Extensions '$work/ext' -StateFile '$work/state.json' -Log { param(\$m) Write-Host \$m } | Out-Null"; }
ver() { python3 -c "import json;print(json.load(open('$work/state.json'))['packages'].get('$1',{}).get('version',''))"; }
http=Company.Activities.Http

psync pilot
[ "$(ver $http)" = 1.0.1 ] && [ -f "$work/ext/$http.dll" ] && pass "PC on pilot installs $http 1.0.1" || fail "pilot sync: $(ver $http)"
if [ -n "$uikit" ]; then [ -f "$work/ext/OpenRPA.UIKit.dll" ] && pass "PC on pilot installs OpenRPA.UIKit" || fail "UIKit not installed"; fi
psync stable
[ "$(ver $http)" = 1.0.0 ] && pass "switching to stable goes back to 1.0.0" || fail "stable sync: $(ver $http)"
if [ -n "$uikit" ]; then [ ! -f "$work/ext/OpenRPA.UIKit.dll" ] && pass "package not in the set is removed (UIKit)" || fail "UIKit still installed"; fi
psh "Install-RpaPackage -Feed '$FEED' -Id '$http' -Version 1.0.1 -Extensions '$work/ext' -StateFile '$work/state.json' -Pin | Out-Null"
psync stable
[ "$(ver $http)" = 1.0.1 ] && pass "pinned version kept by sync" || fail "pin ignored: $(ver $http)"
psh "Set-RpaPin -Id '$http' -Pinned \$false -StateFile '$work/state.json'"; psync stable
[ "$(ver $http)" = 1.0.0 ] && pass "unpinned package follows the set again" || fail "unpin: $(ver $http)"

pilot_first=$(curl -s "$FEED/v3/package/rpa.set.pilot/index.json" | python3 -c "import json,sys;print(json.load(sys.stdin)['versions'][0])")
[ "$(post -d "version=$pilot_first" $P/sets/pilot/rollback)" = 302 ] && pass "pilot rolled back to set $pilot_first" || fail "rollback"
psync pilot
[ "$(ver $http)" = 1.0.0 ] && pass "PC on pilot follows the rollback (1.0.0)" || fail "after rollback: $(ver $http)"
echo "All portal checks passed"
