<#
  CI smoke test for OpenRPA-Platform-Setup.exe on a Windows runner: quiet install, check that
  OpenRPA and the Platform are installed, then quiet uninstall. Do not run it on a real PC.
  With -PreviousSetup, installs that older Setup.exe first, so the upgrade path is tested too.
  Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Test-Bundle.ps1 -Setup <path> [-PreviousSetup <path>]
#>
param([Parameter(Mandatory = $true)][string]$Setup, [string]$PreviousSetup = "")

$ErrorActionPreference = "Stop"
$Setup = (Resolve-Path $Setup).Path
$failures = 0
function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "PASS  $what" -ForegroundColor Green }
    else { Write-Host "FAIL  $what" -ForegroundColor Red; $script:failures++ }
}
function Find-OpenRPA {
    foreach ($c in @(
        (Join-Path $env:LOCALAPPDATA "Programs\OpenRPA\OpenRPA.exe"),  # OpenRPA.msi from this repository (per-user)
        (Join-Path $env:ProgramFiles "OpenRPA\OpenRPA.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "OpenRPA\OpenRPA.exe"))) {
        if ($c -and (Test-Path $c)) { return $c }
    }
    return $null
}
function Run-Setup([string]$arguments, [string]$log, [string]$exe = $Setup) {
    $p = Start-Process $exe -ArgumentList "$arguments /log `"$log`"" -Wait -PassThru
    if ($p.ExitCode -ne 0 -and $p.ExitCode -ne 3010) {
        Get-Content $log -ErrorAction SilentlyContinue | Select-String -Pattern "error|failed" | Select-Object -Last 30
        throw "setup $arguments exited with $($p.ExitCode)"
    }
}

$work = Join-Path $env:TEMP ("bundle-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $work | Out-Null
$folder = Join-Path $env:LOCALAPPDATA "Programs\OpenRPA-Platform"

Check ($null -eq (Find-OpenRPA)) "runner has no OpenRPA before the test"
if ($PreviousSetup) {
    Run-Setup "/quiet" (Join-Path $work "previous.log") (Resolve-Path $PreviousSetup).Path
    $old = Find-OpenRPA
    Check ($null -ne $old) "previous Setup installed OpenRPA ($old)"
    if ($old) { Write-Host ("      previous OpenRPA version: " + (Get-Item $old).VersionInfo.ProductVersion) }
}
Run-Setup "/quiet SERVERURL=wss://bundle.example.local/" (Join-Path $work "install.log")
$exe = Find-OpenRPA
Check ($null -ne $exe) "OpenRPA installed ($exe)"
if ($exe) { Write-Host ("      OpenRPA version: " + (Get-Item $exe).VersionInfo.ProductVersion) }
Check ($exe -and (Get-Item $exe).VersionInfo.ProductVersion -like "*platform.*") "OpenRPA is our own build (not the official MSI)"
Check (Test-Path (Join-Path $folder "OpenRPA-Launcher.ps1")) "OpenRPA Platform installed"
Check (Test-Path (Join-Path ([Environment]::GetFolderPath("Desktop")) "OpenRPA Robot.lnk")) "Desktop shortcut OpenRPA Robot"
$reg = Get-ItemProperty "HKCU:\Software\OpenRPA-Platform" -ErrorAction SilentlyContinue
Check ($reg -and $reg.ServerUrl -eq "wss://bundle.example.local/") "SERVERURL passed from setup to the MSI"
$uninstall = @(Get-ChildItem "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" -ErrorAction SilentlyContinue |
    ForEach-Object { Get-ItemProperty $_.PSPath } | Where-Object { $_.DisplayName -like "OpenRPA Platform*" })
Check ($uninstall.Count -ge 1) ("listed in Apps: " + (($uninstall | ForEach-Object { "$($_.DisplayName) $($_.DisplayVersion)" }) -join "; "))

Run-Setup "/uninstall /quiet" (Join-Path $work "uninstall.log")
Check (-not (Test-Path (Join-Path $folder "OpenRPA-Launcher.ps1"))) "OpenRPA Platform removed"
Check ($null -eq (Find-OpenRPA)) "OpenRPA removed"

if ($failures -gt 0) { Write-Host "$failures check(s) failed" -ForegroundColor Red; exit 1 }
Write-Host "All setup checks passed" -ForegroundColor Green
