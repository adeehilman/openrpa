<#
.SYNOPSIS
  "About OpenRPA Platform": shows the installed versions (Platform, UIKit plugin, OpenRPA), the
  server and mode, and the last update check, like the About page of UiPath Assistant.
  Opened from the Start Menu shortcut the MSI creates. Windows PowerShell 5.1, no admin.
#>
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$launcher = Join-Path $PSScriptRoot "OpenRPA-Launcher.ps1"
$home_dir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"

function Read-Json([string]$path) {
    if (Test-Path $path) { try { return Get-Content $path -Raw | ConvertFrom-Json } catch { } }
    return $null
}

function Get-Info {
    $reg = $null
    try { $reg = Get-ItemProperty "HKCU:\Software\OpenRPA-Platform" -ErrorAction Stop } catch { }
    $appdata_openrpa = Join-Path $env:APPDATA "OpenRPA"
    $openrpa_folder = if (Test-Path (Join-Path $appdata_openrpa "settings.json")) { $appdata_openrpa } else { Join-Path ([Environment]::GetFolderPath("MyDocuments")) "OpenRPA" }
    $settings = Read-Json (Join-Path $openrpa_folder "settings.json")
    $installed = Read-Json (Join-Path $home_dir "installed.json")
    $lastcheck = Read-Json (Join-Path $home_dir "lastcheck.json")
    $dll = Join-Path $openrpa_folder "extensions\OpenRPA.UIKit.dll"

    $exe = $null
    $candidates = @()
    if ($reg -and "$($reg.OpenRPAPath)".Trim()) { $candidates += "$($reg.OpenRPAPath)".Trim() }
    $candidates += @(
        (Join-Path $env:ProgramFiles "OpenRPA\OpenRPA.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "OpenRPA\OpenRPA.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\OpenRPA\OpenRPA.exe"))
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { $exe = $c; break } }

    $plugin = "(not installed)"
    if (Test-Path $dll) {
        $plugin = if ($installed -and $installed.tag) { $installed.tag } else { "installed" }
        $fv = (Get-Item $dll).VersionInfo.FileVersion
        if ($fv) { $plugin += "  (file $fv)" }
    }
    $mode = "(not set)"
    if ($settings -and $settings.PSObject.Properties["isagent"]) { $mode = if ($settings.isagent) { "Robot (agent)" } else { "Designer" } }
    $server = if ($settings -and $settings.wsurl) { "$($settings.wsurl)" } elseif ($reg) { "$($reg.ServerUrl) (not applied yet)" } else { "(not set)" }
    $check = "(never)"
    if ($lastcheck) {
        $check = ([datetime]$lastcheck.checked_at).ToString("dd MMM yyyy HH:mm")
        if ($lastcheck.result -ne "ok") { $check += "  - $($lastcheck.result)" }
    }
    $running = [bool](Get-Process -Name "OpenRPA" -ErrorAction SilentlyContinue)

    return [ordered]@{
        "OpenRPA Platform" = if ($reg -and $reg.Version) { "$($reg.Version)" } else { "(unknown)" }
        "UIKit plugin"     = $plugin
        "OpenRPA"          = if ($exe) { (Get-Item $exe).VersionInfo.ProductVersion } else { "(not installed)" }
        "Server"           = $server
        "Mode"             = $mode
        "Update source"    = if ($reg -and $reg.UpdateSource) { "$($reg.UpdateSource)" } else { "github" }
        "Last update check" = $check
        "OpenRPA running"  = if ($running) { "Yes (updates wait until it is closed)" } else { "No" }
    }
}

$form = New-Object System.Windows.Forms.Form
$form.Text = "About OpenRPA Platform"
$form.Size = New-Object System.Drawing.Size(560, 380)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.MinimizeBox = $false
$form.Font = New-Object System.Drawing.Font("Segoe UI", 10)
$form.BackColor = [System.Drawing.Color]::White

$title = New-Object System.Windows.Forms.Label
$title.Text = "OpenRPA Platform"
$title.Font = New-Object System.Drawing.Font("Segoe UI Semibold", 16)
$title.ForeColor = [System.Drawing.Color]::FromArgb(15, 30, 54)
$title.AutoSize = $true
$title.Location = New-Object System.Drawing.Point(20, 15)
$form.Controls.Add($title)

$list = New-Object System.Windows.Forms.ListView
$list.View = "Details"
$list.FullRowSelect = $true
$list.HeaderStyle = "None"
$list.BorderStyle = "None"
$list.Location = New-Object System.Drawing.Point(20, 60)
$list.Size = New-Object System.Drawing.Size(510, 220)
[void]$list.Columns.Add("Item", 160)
[void]$list.Columns.Add("Value", 340)
$form.Controls.Add($list)

function Fill {
    $list.Items.Clear()
    foreach ($kv in (Get-Info).GetEnumerator()) {
        $item = New-Object System.Windows.Forms.ListViewItem($kv.Key)
        [void]$item.SubItems.Add([string]$kv.Value)
        [void]$list.Items.Add($item)
    }
}

$status = New-Object System.Windows.Forms.Label
$status.AutoSize = $true
$status.ForeColor = [System.Drawing.Color]::FromArgb(90, 101, 112)
$status.Location = New-Object System.Drawing.Point(20, 295)
$form.Controls.Add($status)

$update = New-Object System.Windows.Forms.Button
$update.Text = "Check for updates"
$update.Size = New-Object System.Drawing.Size(150, 32)
$update.Location = New-Object System.Drawing.Point(230, 290)
$update.Add_Click({
    $status.Text = "Checking..."
    $form.Cursor = "WaitCursor"
    $form.Refresh()
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File $launcher -UpdateOnly | Out-Null
    $form.Cursor = "Default"
    Fill
    $status.Text = "Checked. Details: launcher.log"
})
$form.Controls.Add($update)

$log = New-Object System.Windows.Forms.Button
$log.Text = "Open log"
$log.Size = New-Object System.Drawing.Size(70, 32)
$log.Location = New-Object System.Drawing.Point(385, 290)
$log.Add_Click({
    $file = Join-Path $home_dir "launcher.log"
    if (Test-Path $file) { Start-Process notepad.exe $file }
})
$form.Controls.Add($log)

$close = New-Object System.Windows.Forms.Button
$close.Text = "Close"
$close.Size = New-Object System.Drawing.Size(70, 32)
$close.Location = New-Object System.Drawing.Point(460, 290)
$close.Add_Click({ $form.Close() })
$form.Controls.Add($close)
$form.AcceptButton = $close

Fill
[void]$form.ShowDialog()
