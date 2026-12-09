<#
.SYNOPSIS
  Starts OpenRPA after installing the newest OpenRPA.UIKit plugin from GitHub Releases,
  the way UiPath Studio/Assistant update themselves. No admin rights needed.

.DESCRIPTION
  1. Asks GitHub for the newest release whose tag starts with "uikit-v".
  2. If it is newer than what this PC has, downloads OpenRPA.UIKit.zip and copies the DLL
     into the OpenRPA extensions folder (Documents\OpenRPA\extensions, or
     %APPDATA%\OpenRPA\extensions when OpenRPA keeps its settings there).
     The previous DLL is kept in %LOCALAPPDATA%\OpenRPA-Launcher\backup.
  3. Starts OpenRPA.
  If GitHub cannot be reached, OpenRPA starts with the plugin it already has.
  Written for Windows PowerShell 5.1 (built into Windows 10/11).

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File OpenRPA-Launcher.ps1
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File OpenRPA-Launcher.ps1 -CheckOnly
#>
param(
    [string]$Repo = "adeehilman/openrpa",
    [string]$TagPrefix = "uikit-v",
    [string]$AssetName = "OpenRPA.UIKit.zip",
    [string]$OpenRPAPath = "",
    [switch]$CheckOnly,
    [switch]$NoStart
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$home_dir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"
$state_file = Join-Path $home_dir "installed.json"
$log_file = Join-Path $home_dir "launcher.log"
New-Item -ItemType Directory -Force $home_dir | Out-Null

function Say([string]$message, [string]$color = "Gray") {
    $line = "{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $message
    Write-Host $line -ForegroundColor $color
    Add-Content -Path $log_file -Value $line -Encoding UTF8
}

function Get-ExtensionsFolder {
    # Same rule as OpenRPA itself (OpenRPA.Interfaces/Extensions.cs, ProjectsDirectory).
    $appdata_openrpa = Join-Path $env:APPDATA "OpenRPA"
    if (Test-Path (Join-Path $appdata_openrpa "settings.json")) { $root = $appdata_openrpa }
    else { $root = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "OpenRPA" }
    return (Join-Path $root "extensions")
}

function Get-OpenRPAExe {
    if ($OpenRPAPath -and (Test-Path $OpenRPAPath)) { return $OpenRPAPath }
    $candidates = @(
        (Join-Path $env:ProgramFiles "OpenRPA\OpenRPA.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\OpenRPA\OpenRPA.exe")
    )
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { return $c } }
    return $null
}

function Get-TagVersion([string]$tag) {
    try { return [version]($tag.Substring($TagPrefix.Length)) } catch { return [version]"0.0" }
}

$extensions = Get-ExtensionsFolder
$dll_target = Join-Path $extensions "OpenRPA.UIKit.dll"
$installed = $null
if (Test-Path $state_file) { try { $installed = Get-Content $state_file -Raw | ConvertFrom-Json } catch { } }
$installed_tag = if ($installed -and (Test-Path $dll_target)) { $installed.tag } else { "" }

Say "OpenRPA Launcher - repo $Repo" "Cyan"
Say "Extensions folder: $extensions"
Say ("Installed plugin : " + $(if ($installed_tag) { $installed_tag } else { "(none)" }))

try {
    $headers = @{ "User-Agent" = "OpenRPA-Launcher"; "Accept" = "application/vnd.github+json" }
    $releases = Invoke-RestMethod -UseBasicParsing -Headers $headers -TimeoutSec 20 `
        -Uri "https://api.github.com/repos/$Repo/releases?per_page=30"
    $latest = $releases | Where-Object { -not $_.draft -and $_.tag_name -like "$TagPrefix*" } |
        Sort-Object { Get-TagVersion $_.tag_name } -Descending | Select-Object -First 1
    if (-not $latest) { throw "No release with tag $TagPrefix* found" }
    Say "Latest on GitHub : $($latest.tag_name) ($($latest.published_at))"

    $needs_update = (-not $installed_tag) -or ((Get-TagVersion $latest.tag_name) -gt (Get-TagVersion $installed_tag))
    if (-not $needs_update) {
        Say "Plugin is up to date." "Green"
    } elseif ($CheckOnly) {
        Say "Update available: $installed_tag -> $($latest.tag_name) (CheckOnly, nothing changed)" "Yellow"
    } elseif (Get-Process -Name "OpenRPA" -ErrorAction SilentlyContinue) {
        Say "Update available, but OpenRPA is running and holds the DLL. Close OpenRPA and run the launcher again." "Yellow"
    } else {
        $asset = $latest.assets | Where-Object { $_.name -eq $AssetName } | Select-Object -First 1
        if (-not $asset) { throw "Release $($latest.tag_name) has no asset $AssetName" }
        $work = Join-Path $env:TEMP ("openrpa-launcher-" + [guid]::NewGuid().ToString("N"))
        New-Item -ItemType Directory -Force $work | Out-Null
        $zip = Join-Path $work $AssetName
        Say "Downloading $($asset.name) ($([math]::Round($asset.size / 1KB)) KB) ..."
        Invoke-WebRequest -UseBasicParsing -Headers @{ "User-Agent" = "OpenRPA-Launcher" } -TimeoutSec 120 `
            -Uri $asset.browser_download_url -OutFile $zip
        Expand-Archive -Path $zip -DestinationPath (Join-Path $work "x") -Force
        $new_dll = Get-ChildItem (Join-Path $work "x") -Recurse -Filter "OpenRPA.UIKit.dll" | Select-Object -First 1
        if (-not $new_dll) { throw "OpenRPA.UIKit.dll not found in $AssetName" }
        # Files from the internet carry a "downloaded" mark; .NET refuses to load such DLLs.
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

        @{ tag = $latest.tag_name; installed_at = (Get-Date).ToString("s"); file_version = (Get-Item $dll_target).VersionInfo.FileVersion } |
            ConvertTo-Json | Set-Content $state_file -Encoding UTF8
        Say "Updated plugin   : $installed_tag -> $($latest.tag_name)" "Green"
        $whatsnew = ($latest.body -split "`n" | Where-Object { $_ -like "What's new:*" } | Select-Object -First 1)
        if ($whatsnew) { Say $whatsnew.Trim() "Green" }
    }
} catch {
    Say "Update check skipped: $($_.Exception.Message)" "Yellow"
}

if ($CheckOnly -or $NoStart) { return }

if (Get-Process -Name "OpenRPA" -ErrorAction SilentlyContinue) {
    Say "OpenRPA is already running."
    return
}
$exe = Get-OpenRPAExe
if ($exe) {
    Say "Starting $exe" "Cyan"
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe)
} else {
    Say "OpenRPA.exe not found. Run again with -OpenRPAPath 'C:\path\to\OpenRPA.exe'." "Red"
}
