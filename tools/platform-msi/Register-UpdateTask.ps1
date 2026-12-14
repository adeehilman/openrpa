<#
.SYNOPSIS
  Creates or removes the per-user scheduled task "OpenRPA Platform Update" that checks for
  plugin updates at logon and every 4 hours. Called by OpenRPA-Platform.msi; no admin needed.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File Register-UpdateTask.ps1 -Install
  powershell -NoProfile -ExecutionPolicy Bypass -File Register-UpdateTask.ps1 -Uninstall
#>
param([switch]$Install, [switch]$Uninstall)

$ErrorActionPreference = "Stop"
$TaskName = "OpenRPA Platform Update"
$launcher = Join-Path $PSScriptRoot "OpenRPA-Launcher.ps1"
$log_dir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"
$log_file = Join-Path $log_dir "launcher.log"
New-Item -ItemType Directory -Force $log_dir | Out-Null
function Say([string]$message) {
    $line = "{0:yyyy-MM-dd HH:mm:ss}  [task] {1}" -f (Get-Date), $message
    Write-Host $line
    Add-Content -Path $log_file -Value $line -Encoding UTF8
}

if ($Uninstall) {
    try { Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction Stop; Say "Scheduled task removed" }
    catch {
        & schtasks.exe /Delete /TN $TaskName /F 2>&1 | Out-Null
        Say "Scheduled task removed (schtasks) or not present"
    }
    exit 0
}
if (-not $Install) { Write-Host "Use -Install or -Uninstall"; exit 1 }

$powershell = Join-Path $env:WINDIR "System32\WindowsPowerShell\v1.0\powershell.exe"
$ps_args = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$launcher`" -UpdateOnly"
# conhost --headless runs the console program without any window (Windows 10 1809 and later).
if ([Environment]::OSVersion.Version.Build -ge 17763) {
    $exe = Join-Path $env:WINDIR "System32\conhost.exe"
    $arg = "--headless `"$powershell`" $ps_args"
} else {
    $exe = $powershell
    $arg = $ps_args
}
$user = if ($env:USERDOMAIN) { "$env:USERDOMAIN\$env:USERNAME" } else { $env:USERNAME }

try {
    $action = New-ScheduledTaskAction -Execute $exe -Argument $arg -WorkingDirectory $PSScriptRoot
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -ExecutionTimeLimit (New-TimeSpan -Minutes 10) -MultipleInstances IgnoreNew
    # Every 4 hours: a daily trigger repeated for 23 hours (the usual Task Scheduler pattern).
    $every4h = New-ScheduledTaskTrigger -Daily -At "08:15"
    $every4h.Repetition = (New-ScheduledTaskTrigger -Once -At "08:15" -RepetitionInterval (New-TimeSpan -Hours 4) -RepetitionDuration (New-TimeSpan -Hours 23)).Repetition
    $atLogon = New-ScheduledTaskTrigger -AtLogOn -User $user
    $atLogon.Delay = "PT2M"
    $description = "Checks for OpenRPA plugin updates and installs them while OpenRPA is closed. Installed by OpenRPA Platform."
    try {
        Register-ScheduledTask -TaskName $TaskName -Action $action -Principal $principal -Settings $settings `
            -Trigger @($atLogon, $every4h) -Description $description -Force | Out-Null
        Say "Scheduled task registered: at logon and every 4 hours, as $user"
    } catch {
        # Some policies do not let a standard user add a logon trigger; keep the 4-hourly check.
        Say "Logon trigger not allowed ($($_.Exception.Message)); registering the 4-hourly check only"
        Register-ScheduledTask -TaskName $TaskName -Action $action -Principal $principal -Settings $settings `
            -Trigger $every4h -Description $description -Force | Out-Null
        Say "Scheduled task registered: every 4 hours, as $user"
    }
} catch {
    Say "ScheduledTasks module failed ($($_.Exception.Message)); trying schtasks.exe"
    $tr = "`"$exe`" $arg"
    $out = & schtasks.exe /Create /F /TN $TaskName /SC HOURLY /MO 4 /TR $tr 2>&1
    if ($LASTEXITCODE -eq 0) { Say "Scheduled task registered with schtasks: every 4 hours" }
    else { Say "Scheduled task NOT registered: $out"; exit 1 }
}
exit 0
