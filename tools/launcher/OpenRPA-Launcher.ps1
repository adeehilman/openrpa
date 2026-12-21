<#
.SYNOPSIS
  Prepares and starts OpenRPA for a developer or a robot user, the way UiPath Assistant does.
  No admin rights needed.

.DESCRIPTION
  Every time it runs, the launcher:
  1. Reads launcher.config.json next to this script (server, mode, update source, shortcut).
     Command-line parameters override the file.
  2. Points OpenRPA at our own server: writes wsurl (and isagent for robot users) into
     OpenRPA's settings.json, keeping every other key. When the server changes, the old
     login token is removed so OpenRPA asks for a new login. A copy of the previous
     settings.json is kept in %LOCALAPPDATA%\OpenRPA-Launcher\settings-backup.
  3. Installs the newest OpenRPA.UIKit plugin, from GitHub Releases or from an internal
     folder/share, into the OpenRPA extensions folder. The previous DLL is kept in
     %LOCALAPPDATA%\OpenRPA-Launcher\backup.
  4. Creates a Desktop shortcut to itself (once).
  5. Starts OpenRPA. With mode "agent" OpenRPA opens the robot window (list of robots + Play)
     instead of the designer.
  If the update source cannot be reached, OpenRPA starts with the plugin it already has.
  Settings come from, in this order: command-line parameters, launcher.config.json, then
  HKCU\Software\OpenRPA-Platform (written by OpenRPA-Platform.msi: ServerUrl, UpdateSource, Repo, OpenRPAPath).
  -UpdateOnly only updates the plugin (used by the scheduled task the MSI creates): settings.json,
  shortcuts and OpenRPA itself are left alone.
  Written for Windows PowerShell 5.1 (built into Windows 10/11).

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File OpenRPA-Launcher.ps1
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File OpenRPA-Launcher.ps1 -Mode designer -SignOut
#>
param(
    [string]$ConfigFile = "",
    [string]$ServerUrl = "",
    [ValidateSet("", "agent", "designer")]
    [string]$Mode = "",
    [string]$UpdateSource = "",
    [string]$Repo = "",
    [string]$ShortcutName = "",
    [string]$ShortcutCmd = "Start-OpenRPA.cmd",
    [string]$OpenRPAPath = "",
    [string]$PackageFeed = "",
    [ValidateSet("", "pilot", "stable")]
    [string]$Channel = "",
    [switch]$SignOut,
    [switch]$NoShortcut,
    [switch]$NoUpdate,
    [switch]$CheckOnly,
    [switch]$NoStart,
    [switch]$UpdateOnly
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
# Windows PowerShell 5.1 otherwise writes arrays as {"value":[...],"Count":n} in ConvertTo-Json.
Remove-TypeData System.Array -ErrorAction SilentlyContinue

$TagPrefix = "uikit-v"
$AssetName = "OpenRPA.UIKit.zip"
$script_dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$home_dir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"
$state_file = Join-Path $home_dir "installed.json"
$log_file = Join-Path $home_dir "launcher.log"
New-Item -ItemType Directory -Force $home_dir | Out-Null

function Say([string]$message, [string]$color = "Gray") {
    $line = "{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $message
    Write-Host $line -ForegroundColor $color
    Add-Content -Path $log_file -Value $line -Encoding UTF8
}

# ---------------------------------------------------------------- configuration
if (-not $ConfigFile) { $ConfigFile = Join-Path $script_dir "launcher.config.json" }
$cfg = $null
if (Test-Path $ConfigFile) {
    try { $cfg = Get-Content $ConfigFile -Raw | ConvertFrom-Json }
    catch { Say "Cannot read ${ConfigFile}: $($_.Exception.Message)" "Red"; exit 1 }
}
# Values the MSI wrote (msiexec ... SERVERURL=... UPDATESOURCE=...).
$reg = $null
try { $reg = Get-ItemProperty -Path "HKCU:\Software\OpenRPA-Platform" -ErrorAction Stop } catch { }
function Pick([string]$param_value, [string]$key, [string]$default) {
    if ($param_value) { return $param_value }
    if ($cfg -and $cfg.PSObject.Properties[$key] -and "$($cfg.$key)") { return "$($cfg.$key)" }
    if ($reg) {
        $reg_name = $key.Substring(0, 1).ToUpper() + $key.Substring(1)
        if ($reg.PSObject.Properties[$reg_name] -and "$($reg.$reg_name)".Trim()) { return "$($reg.$reg_name)".Trim() }
    }
    return $default
}
$ServerUrl = Pick $ServerUrl "serverUrl" ""
$Mode = Pick $Mode "mode" ""
$UpdateSource = Pick $UpdateSource "updateSource" "github"
$Repo = Pick $Repo "repo" "adeehilman/openrpa"
$ShortcutName = Pick $ShortcutName "shortcutName" ""
$OpenRPAPath = Pick $OpenRPAPath "openrpaPath" ""
# Company package server (BaGetter). When set, the launcher installs the robot set (pilot/stable),
# which includes OpenRPA.UIKit and the team's packages, instead of the single UIKit plugin.
$PackageFeed = Pick $PackageFeed "packageFeed" ""
$Channel = Pick $Channel "channel" "stable"
if ($Mode -and $Mode -notin @("agent", "designer")) { Say "mode must be 'agent' or 'designer', not '$Mode'" "Red"; exit 1 }
if ($ServerUrl -and $ServerUrl -notmatch '^wss?://') { Say "serverUrl must start with wss:// (got '$ServerUrl')" "Red"; exit 1 }
if ($ServerUrl -and -not $ServerUrl.EndsWith("/")) { $ServerUrl += "/" }

# ---------------------------------------------------------------- OpenRPA locations
function Get-OpenRPAFolder {
    # Same rule as OpenRPA itself (OpenRPA.Interfaces/Extensions.cs ProjectsDirectory, Config.cs SettingsFile).
    $appdata_openrpa = Join-Path $env:APPDATA "OpenRPA"
    if (Test-Path (Join-Path $appdata_openrpa "settings.json")) { return $appdata_openrpa }
    return (Join-Path ([Environment]::GetFolderPath("MyDocuments")) "OpenRPA")
}

function Get-OpenRPAExe {
    if ($OpenRPAPath -and (Test-Path $OpenRPAPath)) { return $OpenRPAPath }
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\OpenRPA\OpenRPA.exe"),  # OpenRPA.msi from this repository (per-user)
        (Join-Path $env:ProgramFiles "OpenRPA\OpenRPA.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "OpenRPA\OpenRPA.exe")
    )
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { return $c } }
    return $null
}

function Test-OpenRPARunning { return [bool](Get-Process -Name "OpenRPA" -ErrorAction SilentlyContinue) }

$openrpa_folder = Get-OpenRPAFolder
$settings_file = Join-Path $openrpa_folder "settings.json"
$extensions = Join-Path $openrpa_folder "extensions"
$dll_target = Join-Path $extensions "OpenRPA.UIKit.dll"

Say "OpenRPA Launcher" "Cyan"
Say "OpenRPA folder   : $openrpa_folder"

# ---------------------------------------------------------------- 1. settings.json
function Update-OpenRPASettings {
    $settings = [ordered]@{}
    if (Test-Path $settings_file) {
        $raw = Get-Content $settings_file -Raw
        if ($raw -and $raw.Trim()) {
            $parsed = $raw | ConvertFrom-Json
            foreach ($p in $parsed.PSObject.Properties) { $settings[$p.Name] = $p.Value }
        }
    }
    $current_url = if ($settings.Contains("wsurl") -and $settings["wsurl"]) { "$($settings['wsurl'])" } else { "wss://app.openiap.io/" }
    $current_agent = $settings.Contains("isagent") -and [bool]$settings["isagent"]
    $changes = @()

    if ($ServerUrl -and $current_url.TrimEnd("/") -ne $ServerUrl.TrimEnd("/")) {
        $settings["wsurl"] = $ServerUrl
        $changes += "server $current_url -> $ServerUrl"
    }
    $want_agent = $current_agent
    if ($Mode -eq "agent") { $want_agent = $true }
    if ($Mode -eq "designer") { $want_agent = $false }
    if ($want_agent -ne $current_agent) {
        $settings["isagent"] = $want_agent
        $changes += ("mode " + $(if ($want_agent) { "agent (robot window)" } else { "designer" }))
    }
    $server_changed = [bool]($changes | Where-Object { $_ -like "server *" })
    if ($server_changed -or $SignOut) {
        # The token and saved password belong to the previous server/user.
        foreach ($k in @("jwt", "password", "username")) {
            if ($settings.Contains($k)) { $settings.Remove($k); $changes += "removed saved login ($k)" }
        }
    }

    $mode_now = if ($want_agent) { "agent (robot window)" } else { "designer" }
    $url_now = if ($settings.Contains("wsurl") -and $settings["wsurl"]) { "$($settings['wsurl'])" } else { "wss://app.openiap.io/" }
    Say "Server           : $url_now"
    Say "Mode             : $mode_now"
    if ($changes.Count -eq 0) { return }

    if ($CheckOnly) { Say ("Would change settings.json: " + ($changes -join "; ") + " (CheckOnly)") "Yellow"; return }
    if (Test-OpenRPARunning) {
        Say ("OpenRPA is running, settings.json not changed (" + ($changes -join "; ") + "). Close OpenRPA, also from the tray, and run the launcher again.") "Yellow"
        return
    }
    New-Item -ItemType Directory -Force $openrpa_folder | Out-Null
    if (Test-Path $settings_file) {
        $bdir = Join-Path $home_dir "settings-backup"
        New-Item -ItemType Directory -Force $bdir | Out-Null
        $bfile = Join-Path $bdir ("settings-{0:yyyyMMdd-HHmmss}.json" -f (Get-Date))
        Copy-Item $settings_file $bfile -Force
        Say "Previous settings kept in $bfile"
    }
    $json = $settings | ConvertTo-Json -Depth 32
    [IO.File]::WriteAllText($settings_file, $json, (New-Object Text.UTF8Encoding($false)))
    foreach ($c in $changes) { Say "settings.json    : $c" "Green" }
}

if ($UpdateOnly) { Say "Update only (scheduled check): settings.json not touched." }
else {
    try { Update-OpenRPASettings }
    catch { Say "settings.json not changed: $($_.Exception.Message)" "Red" }
}

# ---------------------------------------------------------------- 2. plugin update
function Get-TagVersion([string]$tag) {
    try { return [version]($tag.Substring($TagPrefix.Length)) } catch { return [version]"0.0" }
}

# Returns @{ tag; notes; zip_url or zip_path; where } for the newest plugin release.
function Get-LatestRelease {
    if ($UpdateSource -eq "github") {
        $headers = @{ "User-Agent" = "OpenRPA-Launcher"; "Accept" = "application/vnd.github+json" }
        $releases = Invoke-RestMethod -UseBasicParsing -Headers $headers -TimeoutSec 20 `
            -Uri "https://api.github.com/repos/$Repo/releases?per_page=30"
        $latest = $releases | Where-Object { -not $_.draft -and $_.tag_name -like "$TagPrefix*" } |
            Sort-Object { Get-TagVersion $_.tag_name } -Descending | Select-Object -First 1
        if (-not $latest) { throw "No release with tag $TagPrefix* in $Repo" }
        $asset = $latest.assets | Where-Object { $_.name -eq $AssetName } | Select-Object -First 1
        if (-not $asset) { throw "Release $($latest.tag_name) has no asset $AssetName" }
        return @{ tag = $latest.tag_name; notes = $latest.body; zip_url = $asset.browser_download_url; where = "GitHub $Repo" }
    }
    # Internal folder or share, e.g. \\fileserver\rpa\openrpa-plugins, holding latest.json + the zip:
    #   { "tag": "uikit-v1.0.5", "asset": "OpenRPA.UIKit.zip", "notes": "What's new: ..." }
    $manifest = Join-Path $UpdateSource "latest.json"
    if (-not (Test-Path $manifest)) { throw "$manifest not found" }
    $m = Get-Content $manifest -Raw | ConvertFrom-Json
    $asset_name = if ($m.asset) { $m.asset } else { $AssetName }
    $zip = Join-Path $UpdateSource $asset_name
    if (-not (Test-Path $zip)) { throw "$zip not found" }
    return @{ tag = $m.tag; notes = $m.notes; zip_path = $zip; where = $UpdateSource }
}

function Update-Plugin {
    $installed = $null
    if (Test-Path $state_file) { try { $installed = Get-Content $state_file -Raw | ConvertFrom-Json } catch { } }
    $installed_tag = if ($installed -and (Test-Path $dll_target)) { $installed.tag } else { "" }
    Say ("Installed plugin : " + $(if ($installed_tag) { $installed_tag } else { "(none)" }))

    $latest = Get-LatestRelease
    Say "Latest plugin    : $($latest.tag) ($($latest.where))"
    $needs_update = (-not $installed_tag) -or ((Get-TagVersion $latest.tag) -gt (Get-TagVersion $installed_tag))
    if (-not $needs_update) { Say "Plugin is up to date." "Green"; return }
    if ($CheckOnly) { Say "Update available: $installed_tag -> $($latest.tag) (CheckOnly, nothing changed)" "Yellow"; return }
    if (Test-OpenRPARunning) {
        Say "Update available, but OpenRPA is running and holds the DLL. Close OpenRPA and run the launcher again." "Yellow"
        return
    }

    $work = Join-Path $env:TEMP ("openrpa-launcher-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force $work | Out-Null
    $zip = Join-Path $work $AssetName
    if ($latest.zip_url) {
        Say "Downloading $AssetName ..."
        Invoke-WebRequest -UseBasicParsing -Headers @{ "User-Agent" = "OpenRPA-Launcher" } -TimeoutSec 120 `
            -Uri $latest.zip_url -OutFile $zip
    } else {
        Copy-Item $latest.zip_path $zip -Force
    }
    Expand-Archive -Path $zip -DestinationPath (Join-Path $work "x") -Force
    $new_dll = Get-ChildItem (Join-Path $work "x") -Recurse -Filter "OpenRPA.UIKit.dll" | Select-Object -First 1
    if (-not $new_dll) { throw "OpenRPA.UIKit.dll not found in $AssetName" }
    # Files from the internet or a share carry a "downloaded" mark; .NET refuses to load such DLLs.
    Unblock-File -Path $new_dll.FullName

    New-Item -ItemType Directory -Force $extensions | Out-Null
    if (Test-Path $dll_target) {
        $backup = Join-Path $home_dir ("backup\" + $(if ($installed_tag) { $installed_tag } else { "unknown" }))
        New-Item -ItemType Directory -Force $backup | Out-Null
        Copy-Item $dll_target $backup -Force
        Say "Previous DLL kept in $backup"
    }
    Copy-Item $new_dll.FullName $dll_target -Force
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue

    @{ tag = $latest.tag; installed_at = (Get-Date).ToString("s"); file_version = (Get-Item $dll_target).VersionInfo.FileVersion } |
        ConvertTo-Json | Set-Content $state_file -Encoding UTF8
    Say "Updated plugin   : $installed_tag -> $($latest.tag)" "Green"
    $whatsnew = ("$($latest.notes)" -split "`n" | Where-Object { $_ -like "What's new:*" } | Select-Object -First 1)
    if ($whatsnew) { Say $whatsnew.Trim() "Green" }
}

# Last update check, shown by "About OpenRPA Platform".
function Save-LastCheck([string]$result) {
    try {
        @{ checked_at = (Get-Date).ToString("s"); source = $UpdateSource; result = $result } |
            ConvertTo-Json | Set-Content (Join-Path $home_dir "lastcheck.json") -Encoding UTF8
    } catch { }
}

function Update-FromPackageServer {
    Import-Module (Join-Path $script_dir "RpaPackages.psm1") -Force
    Say "Package server   : $PackageFeed (set $Channel)"
    # OpenRPA's own project Package Manager reads NuGet.Config: add our server there too.
    try { if (Set-RpaNuGetSource -Feed $PackageFeed) { Say "NuGet.Config     : added $PackageFeed for OpenRPA's project Package Manager" "Green" } }
    catch { Say "NuGet.Config not changed: $($_.Exception.Message)" "Yellow" }
    if ($CheckOnly) {
        $set = Get-RpaSet $PackageFeed $Channel
        if ($set) { Say ("Set {0} {1}: {2} (CheckOnly)" -f $set.Id, $set.Version, (($set.Packages | ForEach-Object { "$($_.Id) $($_.Version)" }) -join ", ")) "Yellow" }
        return
    }
    $result = Sync-RpaSet -Feed $PackageFeed -Channel $Channel -Extensions $extensions -StateFile (Join-Path $home_dir "packages.json") -Log { param($m) Say $m }
    if ($result.Changed.Count -gt 0) { Say ("Installed {0} package change(s) from set {1}" -f $result.Changed.Count, $result.Set.Version) "Green" }
}

if ($NoUpdate) { Say "Plugin update skipped (-NoUpdate)." }
elseif ($PackageFeed) {
    try { Update-FromPackageServer; Save-LastCheck "ok" }
    catch { Say "Package update skipped: $($_.Exception.Message)" "Yellow"; Save-LastCheck ("failed: " + $_.Exception.Message) }
}
else {
    try { Update-Plugin; Save-LastCheck "ok" }
    catch { Say "Update check skipped: $($_.Exception.Message)" "Yellow"; Save-LastCheck ("failed: " + $_.Exception.Message) }
}

# ---------------------------------------------------------------- 3. Desktop shortcut
function New-DesktopShortcut {
    $desktop = [Environment]::GetFolderPath("Desktop")
    $lnk = Join-Path $desktop ($ShortcutName + ".lnk")
    if (Test-Path $lnk) { return }
    $cmd = Join-Path $script_dir $ShortcutCmd
    if (-not (Test-Path $cmd)) { Say "Shortcut not made: $cmd not found" "Yellow"; return }
    $shell = New-Object -ComObject WScript.Shell
    $s = $shell.CreateShortcut($lnk)
    $s.TargetPath = $cmd
    $s.WorkingDirectory = $script_dir
    $s.WindowStyle = 7   # minimized: the console only shows the update log
    $exe = Get-OpenRPAExe
    if ($exe) { $s.IconLocation = "$exe,0" }
    $s.Description = "Update OpenRPA plugins and start OpenRPA"
    $s.Save()
    Say "Desktop shortcut : $lnk" "Green"
}

if ($ShortcutName -and -not $NoShortcut -and -not $CheckOnly -and -not $UpdateOnly) {
    try { New-DesktopShortcut }
    catch { Say "Shortcut not made: $($_.Exception.Message)" "Yellow" }
}

# ---------------------------------------------------------------- 4. start OpenRPA
if ($CheckOnly -or $NoStart -or $UpdateOnly) { return }

if (Test-OpenRPARunning) {
    Say "OpenRPA is already running."
    return
}
$exe = Get-OpenRPAExe
if ($exe) {
    Say "Starting $exe" "Cyan"
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe)
} else {
    Say "OpenRPA.exe not found. Set openrpaPath in launcher.config.json or run with -OpenRPAPath 'C:\path\to\OpenRPA.exe'." "Red"
    # Started from a minimized shortcut: make the problem visible.
    try { (New-Object -ComObject WScript.Shell).Popup("OpenRPA is not installed (OpenRPA.exe not found). Install OpenRPA first, then open this shortcut again.", 0, "OpenRPA", 16) | Out-Null } catch { }
}
