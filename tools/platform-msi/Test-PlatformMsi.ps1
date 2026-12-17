<#
  CI smoke test for OpenRPA-Platform.msi on a Windows runner: install per-user, check files,
  shortcuts, settings and the scheduled task, then uninstall and check that they are gone.
  Do not run it on a real OpenRPA PC.
  Usage: powershell -NoProfile -ExecutionPolicy Bypass -File Test-PlatformMsi.ps1 -Msi <path>
#>
param([Parameter(Mandatory = $true)][string]$Msi)

$ErrorActionPreference = "Stop"
$Msi = (Resolve-Path $Msi).Path
$failures = 0
function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Host "PASS  $what" -ForegroundColor Green }
    else { Write-Host "FAIL  $what" -ForegroundColor Red; $script:failures++ }
}
function Run-Msiexec([string]$arguments, [string]$log) {
    $p = Start-Process msiexec.exe -ArgumentList "$arguments /qn /l*v `"$log`"" -Wait -PassThru
    if ($p.ExitCode -ne 0) {
        Get-Content $log -ErrorAction SilentlyContinue | Select-String -Pattern "error|Return value 3" | Select-Object -Last 30
        throw "msiexec $arguments exited with $($p.ExitCode)"
    }
}

$folder = Join-Path $env:LOCALAPPDATA "Programs\OpenRPA-Platform"
$desktop = [Environment]::GetFolderPath("Desktop")
$menu = Join-Path ([Environment]::GetFolderPath("Programs")) "OpenRPA Platform"
$task = "OpenRPA Platform Update"
$work = Join-Path $env:TEMP ("platform-msi-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $work | Out-Null

# 1. Install with a custom server, the way IT would deploy it.
Run-Msiexec "/i `"$Msi`" SERVERURL=wss://rpa.example.local/ UPDATESOURCE=\\fileserver\rpa\plugins PACKAGEFEED=http://rpa.example.local:5000 CHANNEL=pilot" (Join-Path $work "install.log")
Check (Test-Path (Join-Path $folder "OpenRPA-Launcher.ps1")) "launcher installed in $folder"
Check (Test-Path (Join-Path $folder "Register-UpdateTask.ps1")) "task script installed"
Check (Test-Path (Join-Path $folder "RpaPackages.psm1")) "package module installed"
Check (Test-Path (Join-Path $menu "OpenRPA Package Manager.lnk")) "Start Menu shortcut 'OpenRPA Package Manager'"
foreach ($name in @("OpenRPA Robot", "OpenRPA Designer")) {
    $lnk = Join-Path $desktop "$name.lnk"
    Check (Test-Path $lnk) "Desktop shortcut '$name'"
    Check (Test-Path (Join-Path $menu "$name.lnk")) "Start Menu shortcut '$name'"
    if (Test-Path $lnk) {
        $lnk_args = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).Arguments
        $mode = if ($name -like "*Robot") { "agent" } else { "designer" }
        Check ($lnk_args -like "*-Mode $mode*") "'$name' opens mode $mode ($lnk_args)"
    }
}
$reg = Get-ItemProperty "HKCU:\Software\OpenRPA-Platform"
Check ($reg.ServerUrl -eq "wss://rpa.example.local/") "SERVERURL stored in the registry"
Check ($reg.UpdateSource -eq "\\fileserver\rpa\plugins") "UPDATESOURCE stored in the registry"
Check ($reg.PackageFeed -eq "http://rpa.example.local:5000" -and $reg.Channel -eq "pilot") "PACKAGEFEED and CHANNEL stored in the registry"
$t = Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue
Check ($null -ne $t) "scheduled task '$task' registered"
if ($t) {
    Check (($t.Actions | Select-Object -First 1).Arguments -like "*-UpdateOnly*") "task runs the launcher with -UpdateOnly"
    Write-Host ("      triggers: " + (($t.Triggers | ForEach-Object { $_.CimClass.CimClassName }) -join ", "))
}

# 2. The launcher reads the server from the registry when it has no config file.
$probe = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $folder "OpenRPA-Launcher.ps1") -CheckOnly -NoUpdate -Mode agent 2>&1 | Out-String
Check ($probe -match "rpa\.example\.local") "launcher picks up SERVERURL from the registry"

# 3. Uninstall removes everything the MSI added.
Run-Msiexec "/x `"$Msi`"" (Join-Path $work "uninstall.log")
Check (-not (Test-Path (Join-Path $folder "OpenRPA-Launcher.ps1"))) "launcher removed"
Check (-not (Test-Path (Join-Path $desktop "OpenRPA Robot.lnk"))) "Desktop shortcut removed"
Check (-not (Test-Path $menu)) "Start Menu folder removed"
Check ($null -eq (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)) "scheduled task removed"
$left = Get-ItemProperty "HKCU:\Software\OpenRPA-Platform" -ErrorAction SilentlyContinue
Check (-not ($left -and $left.PSObject.Properties["ServerUrl"])) "registry settings removed"

Write-Host ""
Get-Content (Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher\launcher.log") -ErrorAction SilentlyContinue | Select-Object -Last 15
if ($failures -gt 0) { Write-Host "$failures check(s) failed" -ForegroundColor Red; exit 1 }
Write-Host "All MSI checks passed" -ForegroundColor Green
