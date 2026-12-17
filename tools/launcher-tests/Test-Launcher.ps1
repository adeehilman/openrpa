<#
  Smoke test for tools/launcher/OpenRPA-Launcher.ps1, run by CI on a Windows runner with
  Windows PowerShell 5.1 (the version user PCs have). It works on the runner's own
  Documents\OpenRPA folder and Desktop, so do not run it on a real OpenRPA PC.
  Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Test-Launcher.ps1 -Dll <path to OpenRPA.UIKit.dll>
#>
param([Parameter(Mandatory = $true)][string]$Dll)

$ErrorActionPreference = "Stop"
Remove-TypeData System.Array -ErrorAction SilentlyContinue
$launcher = Join-Path $PSScriptRoot "..\launcher\OpenRPA-Launcher.ps1" | Resolve-Path
$failures = 0
function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "PASS  $what" -ForegroundColor Green }
    else { Write-Host "FAIL  $what" -ForegroundColor Red; $script:failures++ }
}
function Run-Launcher([string[]]$launcher_args) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher @launcher_args
    if ($LASTEXITCODE -ne 0) { throw "launcher exited with $LASTEXITCODE" }
}

# 0. The script parses under Windows PowerShell 5.1.
$tokens = $null; $errors = $null
[System.Management.Automation.Language.Parser]::ParseFile($launcher, [ref]$tokens, [ref]$errors) | Out-Null
Check ($errors.Count -eq 0) "launcher parses without errors ($($errors.Count))"

if (Test-Path (Join-Path $env:APPDATA "OpenRPA\settings.json")) { throw "Runner already has %APPDATA%\OpenRPA\settings.json" }
$openrpa = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "OpenRPA"
$settings_file = Join-Path $openrpa "settings.json"
$home_dir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"
New-Item -ItemType Directory -Force $openrpa | Out-Null
Remove-Item $home_dir -Recurse -Force -ErrorAction SilentlyContinue

# A settings.json shaped like the one OpenRPA 1.4.57 writes.
@'
{
  "wsurl": "wss://app.openiap.io/",
  "username": "dev@example.com",
  "jwt": "AQIDBAU=",
  "password": "BgcICQ==",
  "isagent": false,
  "culture": "id-ID",
  "openworkflows": [ "5f1e" ],
  "properties": {
    "OpenRPA.Windows": { "enable_cache": true, "names": [ "a", "b" ] }
  }
}
'@ | Set-Content $settings_file -Encoding UTF8

$work = Join-Path $env:TEMP ("launcher-test-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $work | Out-Null
$cfg = Join-Path $work "launcher.config.json"
'{ "serverUrl": "wss://rpa.example.local", "mode": "agent", "updateSource": "github" }' | Set-Content $cfg -Encoding UTF8

# 1. Robot mode: server + agent written, old login removed, everything else kept.
Run-Launcher @("-ConfigFile", $cfg, "-NoUpdate", "-NoShortcut", "-NoStart")
$s = Get-Content $settings_file -Raw | ConvertFrom-Json
Check ($s.wsurl -eq "wss://rpa.example.local/") "wsurl points at the configured server (with trailing slash)"
Check ($s.isagent -eq $true) "isagent is true"
Check (-not $s.PSObject.Properties["jwt"]) "jwt removed when the server changes"
Check (-not $s.PSObject.Properties["password"]) "password removed when the server changes"
Check (-not $s.PSObject.Properties["username"]) "username removed when the server changes"
Check ($s.culture -eq "id-ID") "other keys kept (culture)"
Check (($s.openworkflows -is [array]) -and $s.openworkflows.Count -eq 1 -and $s.openworkflows[0] -eq "5f1e") "one-item array stays an array"
Check ($s.properties.'OpenRPA.Windows'.enable_cache -eq $true -and $s.properties.'OpenRPA.Windows'.names.Count -eq 2) "nested properties kept"
Check (-not ((Get-Content $settings_file -Raw) -match '"Count"')) "no PowerShell array wrapper in the file"
$bytes = [IO.File]::ReadAllBytes($settings_file)
Check (-not ($bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB)) "written without a byte-order mark"
$backups = @(Get-ChildItem (Join-Path $home_dir "settings-backup") -Filter *.json)
Check ($backups.Count -eq 1) "previous settings.json backed up"

# 2. Running again changes nothing.
Start-Sleep -Seconds 1
Run-Launcher @("-ConfigFile", $cfg, "-NoUpdate", "-NoShortcut", "-NoStart")
$backups = @(Get-ChildItem (Join-Path $home_dir "settings-backup") -Filter *.json)
Check ($backups.Count -eq 1) "second run is a no-op (no new backup)"

# 3. Developer mode switches back to the designer and keeps the server.
Start-Sleep -Seconds 1
Run-Launcher @("-ConfigFile", $cfg, "-Mode", "designer", "-NoUpdate", "-NoShortcut", "-NoStart")
$s = Get-Content $settings_file -Raw | ConvertFrom-Json
Check ($s.isagent -eq $false) "-Mode designer sets isagent false"
Check ($s.wsurl -eq "wss://rpa.example.local/") "-Mode designer keeps the server"

# 4. -SignOut removes a login that OpenRPA saved meanwhile.
$raw = (Get-Content $settings_file -Raw) -replace '"wsurl"', '"username": "user1", "wsurl"'
[IO.File]::WriteAllText($settings_file, $raw)
Start-Sleep -Seconds 1
Run-Launcher @("-ConfigFile", $cfg, "-SignOut", "-NoUpdate", "-NoShortcut", "-NoStart")
$s = Get-Content $settings_file -Raw | ConvertFrom-Json
Check (-not $s.PSObject.Properties["username"]) "-SignOut removes the saved login"

# 5. Plugin update from an internal folder/share instead of GitHub.
$share = Join-Path $work "share"
New-Item -ItemType Directory -Force $share | Out-Null
Compress-Archive -Path $Dll -DestinationPath (Join-Path $share "OpenRPA.UIKit.zip")
'{ "tag": "uikit-v9.9.9", "asset": "OpenRPA.UIKit.zip", "notes": "What''s new: test from share" }' |
    Set-Content (Join-Path $share "latest.json") -Encoding UTF8
Run-Launcher @("-ConfigFile", $cfg, "-UpdateSource", $share, "-NoShortcut", "-NoStart")
$installed_dll = Join-Path $openrpa "extensions\OpenRPA.UIKit.dll"
Check (Test-Path $installed_dll) "plugin installed from the folder source"
$state = Get-Content (Join-Path $home_dir "installed.json") -Raw | ConvertFrom-Json
Check ($state.tag -eq "uikit-v9.9.9") "installed.json records the folder release tag"

# 6. Desktop shortcut.
$lnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "Launcher Test Robot.lnk"
Remove-Item $lnk -ErrorAction SilentlyContinue
Run-Launcher @("-ConfigFile", $cfg, "-ShortcutName", "Launcher Test Robot", "-NoUpdate", "-NoStart")
Check (Test-Path $lnk) "Desktop shortcut created"
if (Test-Path $lnk) {
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath
    Check ($target -like "*Start-OpenRPA.cmd") "shortcut opens Start-OpenRPA.cmd ($target)"
}

# 7. -UpdateOnly (the scheduled task) leaves settings.json alone, even with another mode/server.
$before = Get-Content $settings_file -Raw
Run-Launcher @("-ConfigFile", $cfg, "-UpdateOnly", "-Mode", "agent", "-ServerUrl", "wss://other.example.local/", "-NoUpdate")
Check ((Get-Content $settings_file -Raw) -eq $before) "-UpdateOnly does not change settings.json"

# 8. Package-server pieces parse and work under Windows PowerShell 5.1.
foreach ($f in @("..\launcher\RpaPackages.psm1", "..\platform-msi\PackageManager.ps1", "..\platform-msi\About.ps1", "..\platform-msi\Register-UpdateTask.ps1")) {
    $path = Join-Path $PSScriptRoot $f | Resolve-Path
    $tokens = $null; $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors) | Out-Null
    Check ($errors.Count -eq 0) "$(Split-Path $path -Leaf) parses in PowerShell $($PSVersionTable.PSVersion) ($($errors.Count) errors)"
}
Import-Module (Join-Path $PSScriptRoot "..\launcher\RpaPackages.psm1" | Resolve-Path) -Force
Check ((Get-RpaSetId "pilot") -eq "RPA.Set.Pilot") "set id for pilot"
$sf = Join-Path $work "packages.json"
$st = Read-RpaState $sf
$st.packages["Company.Activities.Http"] = [pscustomobject]@{ version = "1.0.1"; files = @("Company.Activities.Http.dll"); pinned = $true; installed_at = "x" }
$o = [ordered]@{ packages = $st.packages; set = $null; updated = "x" }
[IO.File]::WriteAllText($sf, ($o | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))
$back = Read-RpaState $sf
Check ((@($back.packages["Company.Activities.Http"].files)).Count -eq 1 -and $back.packages["Company.Activities.Http"].pinned) "package state round-trips (one-file array, pinned)"
Set-RpaPin -Id "Company.Activities.Http" -Pinned $false -StateFile $sf
Check (-not (Read-RpaState $sf).packages["Company.Activities.Http"].pinned) "Set-RpaPin writes the state"
# The launcher with a package server it cannot reach still starts (update skipped, not crashed).
# It also adds the server to the user's NuGet.Config: back that file up and restore it at the end,
# so later CI steps (dotnet tool install) do not see the fake source.
$ncfg = Join-Path $env:APPDATA "NuGet\NuGet.Config"
$ncfgBackup = if (Test-Path $ncfg) { Get-Content $ncfg -Raw } else { $null }
Run-Launcher @("-ConfigFile", $cfg, "-PackageFeed", "http://127.0.0.1:9", "-Channel", "pilot", "-NoShortcut", "-NoStart")
Check ((Get-Content (Join-Path $home_dir "launcher.log") -Raw) -match "Package update skipped") "unreachable package server: update skipped, launcher continues"
Check ((Test-Path $ncfg) -and ((Get-Content $ncfg -Raw) -match 'key="RPA Packages" value="http://127.0.0.1:9/v3/index.json"')) "RPA Packages source added to NuGet.Config"
$before = (Get-Content $ncfg -Raw)
Check (-not (Set-RpaNuGetSource -Feed "http://127.0.0.1:9")) "NuGet.Config unchanged on a second run"
Check (([regex]::Matches((Get-Content $ncfg -Raw), 'RPA Packages')).Count -eq 1 -and ((Get-Content $ncfg -Raw) -match 'nuget.org|packageSources')) "existing NuGet sources kept, no duplicate"
Check ((Get-Content $ncfg -Raw) -match 'allowInsecureConnections="true"') "plain-HTTP package server marked allowInsecureConnections"
if ($null -ne $ncfgBackup) { [IO.File]::WriteAllText($ncfg, $ncfgBackup) } else { Remove-Item $ncfg -Force -ErrorAction SilentlyContinue }

Write-Host ""
Get-Content (Join-Path $home_dir "launcher.log") | Select-Object -Last 40
if ($failures -gt 0) { Write-Host "$failures check(s) failed" -ForegroundColor Red; exit 1 }
Write-Host "All launcher checks passed" -ForegroundColor Green
