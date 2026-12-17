<#
.SYNOPSIS
  OpenRPA Package Manager, like "Manage Packages" in UiPath Studio: lists the activity packages on the
  company package server, shows what is installed on this PC, and installs, updates, rolls back or
  removes them. A version picked here is "pinned": the scheduled update leaves it alone until you
  click "Follow set" again. Windows PowerShell 5.1, no admin. Opened from the Start Menu.
#>
param([string]$PackageFeed = "", [string]$Channel = "")

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$launcherDir = if (Test-Path (Join-Path $here "RpaPackages.psm1")) { $here } else { Join-Path $here "..\launcher" }
Import-Module (Join-Path $launcherDir "RpaPackages.psm1") -Force

$reg = $null
try { $reg = Get-ItemProperty "HKCU:\Software\OpenRPA-Platform" -ErrorAction Stop } catch { }
if (-not $PackageFeed -and $reg -and "$($reg.PackageFeed)".Trim()) { $PackageFeed = "$($reg.PackageFeed)".Trim() }
if (-not $Channel) { $Channel = if ($reg -and "$($reg.Channel)".Trim()) { "$($reg.Channel)".Trim() } else { "stable" } }
$homeDir = Join-Path $env:LOCALAPPDATA "OpenRPA-Launcher"
$stateFile = Join-Path $homeDir "packages.json"
$appdataOpenRPA = Join-Path $env:APPDATA "OpenRPA"
$openrpaFolder = if (Test-Path (Join-Path $appdataOpenRPA "settings.json")) { $appdataOpenRPA } else { Join-Path ([Environment]::GetFolderPath("MyDocuments")) "OpenRPA" }
$extensions = Join-Path $openrpaFolder "extensions"

function Show-Message([string]$text, [string]$icon = "Information") {
    [void][System.Windows.Forms.MessageBox]::Show($text, "OpenRPA Package Manager", "OK", $icon)
}

if (-not $PackageFeed) {
    Show-Message "No package server is set. Install OpenRPA Platform with PACKAGEFEED=http://<server>:5000 (ask your RPA admin)." "Warning"
    return
}

$form = New-Object System.Windows.Forms.Form
$form.Text = "OpenRPA Package Manager"
$form.Size = New-Object System.Drawing.Size(860, 520)
$form.StartPosition = "CenterScreen"
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9.5)
$form.BackColor = [System.Drawing.Color]::White

$header = New-Object System.Windows.Forms.Label
$header.AutoSize = $true
$header.Location = New-Object System.Drawing.Point(14, 10)
$header.Font = New-Object System.Drawing.Font("Segoe UI Semibold", 11)
$header.ForeColor = [System.Drawing.Color]::FromArgb(15, 30, 54)
$form.Controls.Add($header)

$list = New-Object System.Windows.Forms.ListView
$list.View = "Details"; $list.FullRowSelect = $true; $list.MultiSelect = $false; $list.HideSelection = $false
$list.Location = New-Object System.Drawing.Point(14, 40)
$list.Size = New-Object System.Drawing.Size(815, 330)
$list.Anchor = "Top,Left,Right,Bottom"
foreach ($c in @(@("Package", 250), @("Installed", 90), @("Latest", 80), @("In set", 80), @("Status", 290))) { [void]$list.Columns.Add($c[0], $c[1]) }
$form.Controls.Add($list)

$versionLabel = New-Object System.Windows.Forms.Label
$versionLabel.Text = "Version:"; $versionLabel.AutoSize = $true
$versionLabel.Location = New-Object System.Drawing.Point(14, 385); $versionLabel.Anchor = "Bottom,Left"
$form.Controls.Add($versionLabel)
$versions = New-Object System.Windows.Forms.ComboBox
$versions.DropDownStyle = "DropDownList"
$versions.Location = New-Object System.Drawing.Point(70, 381); $versions.Size = New-Object System.Drawing.Size(110, 24); $versions.Anchor = "Bottom,Left"
$form.Controls.Add($versions)

$status = New-Object System.Windows.Forms.Label
$status.AutoSize = $false; $status.Size = New-Object System.Drawing.Size(815, 22)
$status.Location = New-Object System.Drawing.Point(14, 455); $status.Anchor = "Bottom,Left,Right"
$status.ForeColor = [System.Drawing.Color]::FromArgb(90, 101, 112)
$form.Controls.Add($status)

$script:rows = @()
function New-Button([string]$text, [int]$x, [int]$y, [int]$w, [scriptblock]$onClick) {
    $b = New-Object System.Windows.Forms.Button
    $b.Text = $text; $b.Location = New-Object System.Drawing.Point($x, $y); $b.Size = New-Object System.Drawing.Size($w, 30); $b.Anchor = "Bottom,Left"
    $b.Add_Click($onClick)
    $form.Controls.Add($b)
    return $b
}

function Refresh-List {
    $form.Cursor = "WaitCursor"; $status.Text = "Loading..."; $form.Refresh()
    $list.Items.Clear(); $script:rows = @()
    try {
        $feedPkgs = @(Get-RpaFeedPackages $PackageFeed)
        $set = Get-RpaSet $PackageFeed $Channel
        $state = Read-RpaState $stateFile
        $inSet = @{}
        if ($set) { foreach ($p in $set.Packages) { $inSet[$p.Id] = $p.Version } }
        $ids = @($feedPkgs | ForEach-Object { $_.Id }) + @($state.packages.Keys) | Sort-Object -Unique
        foreach ($id in $ids) {
            $f = $feedPkgs | Where-Object { $_.Id -eq $id } | Select-Object -First 1
            $have = $state.packages[$id]
            $installed = if ($have) { "$($have.version)" } else { "" }
            $latest = if ($f) { $f.Latest } else { "" }
            $setVersion = if ($inSet.ContainsKey($id)) { $inSet[$id] } else { "" }
            $note = if (-not $have) { if ($setVersion) { "Not installed yet (set has $setVersion)" } else { "Not installed" } }
                elseif ($have.pinned) { "Pinned by you (the scheduled update leaves it)" }
                elseif ($setVersion -and $setVersion -ne $installed) { "Follows set; $setVersion at next update" }
                else { "Follows set $Channel" }
            if ($have -and $latest -and $installed -ne "local" -and ([version]$latest -gt [version]$installed)) { $note = "Update available. " + $note }
            $item = New-Object System.Windows.Forms.ListViewItem($id)
            foreach ($v in @($installed, $latest, $setVersion, $note)) { [void]$item.SubItems.Add([string]$v) }
            if ($have -and $have.pinned) { $item.ForeColor = [System.Drawing.Color]::FromArgb(242, 140, 40) }
            [void]$list.Items.Add($item)
            $script:rows += [pscustomobject]@{ Id = $id; Versions = $(if ($f) { @($f.Versions) } else { @() }); Installed = $installed }
        }
        $header.Text = "Package server: $PackageFeed    Set: $Channel" + $(if ($set) { " $($set.Version)" } else { " (not published yet)" })
        $status.Text = "OpenRPA folder: $extensions" + $(if (Test-RpaOpenRPARunning) { "    |    OpenRPA is running: close it (also from the tray) before changing packages." } else { "" })
    } catch {
        $status.Text = "Cannot reach the package server: $($_.Exception.Message)"
    }
    $form.Cursor = "Default"
}

function Selected { if ($list.SelectedIndices.Count -eq 0) { return $null }; return $script:rows[$list.SelectedIndices[0]] }

$list.Add_SelectedIndexChanged({
    $versions.Items.Clear()
    $r = Selected
    if (-not $r) { return }
    foreach ($v in ($r.Versions | Sort-Object { [version]$_ } -Descending)) { [void]$versions.Items.Add($v) }
    if ($versions.Items.Count -gt 0) { $versions.SelectedIndex = 0 }
})

function Require-Closed {
    if (Test-RpaOpenRPARunning) { Show-Message "Close OpenRPA first (also from the tray icon), then try again." "Warning"; return $false }
    return $true
}

[void](New-Button "Install this version" 190 378 140 {
    $r = Selected
    if (-not $r -or -not $versions.SelectedItem) { return }
    if (-not (Require-Closed)) { return }
    try {
        Install-RpaPackage -Feed $PackageFeed -Id $r.Id -Version "$($versions.SelectedItem)" -Extensions $extensions -StateFile $stateFile -Pin | Out-Null
        $status.Text = "$($r.Id) $($versions.SelectedItem) installed and pinned. Open OpenRPA to use it."
    } catch { Show-Message $_.Exception.Message "Error" }
    Refresh-List
})
[void](New-Button "Follow set" 336 378 100 {
    $r = Selected
    if (-not $r) { return }
    if (-not (Require-Closed)) { return }
    Set-RpaPin -Id $r.Id -Pinned $false -StateFile $stateFile
    try { $res = Sync-RpaSet -Feed $PackageFeed -Channel $Channel -Extensions $extensions -StateFile $stateFile -Log { param($m) }; $status.Text = "$($r.Id) follows set $Channel again ($($res.Changed.Count) change(s))." }
    catch { Show-Message $_.Exception.Message "Error" }
    Refresh-List
})
[void](New-Button "Uninstall" 442 378 90 {
    $r = Selected
    if (-not $r) { return }
    if (-not (Require-Closed)) { return }
    Uninstall-RpaPackage -Id $r.Id -Extensions $extensions -StateFile $stateFile
    $status.Text = "$($r.Id) removed. Note: if it is in the set and not pinned, the scheduled update installs it again."
    Refresh-List
})
[void](New-Button "Install from file..." 538 378 140 {
    if (-not (Require-Closed)) { return }
    $dlg = New-Object System.Windows.Forms.OpenFileDialog
    $dlg.Filter = "Activity package (*.nupkg;*.dll)|*.nupkg;*.dll"
    if ($dlg.ShowDialog() -ne "OK") { return }
    try {
        if ($dlg.FileName -like "*.nupkg") {
            $n = Read-RpaNuspec $dlg.FileName
            Install-RpaPackage -Feed $PackageFeed -Id $n.Id -Version $n.Version -Extensions $extensions -StateFile $stateFile -Pin -Nupkg $dlg.FileName | Out-Null
            $status.Text = "$($n.Id) $($n.Version) installed from file and pinned."
        } else {
            $name = [IO.Path]::GetFileName($dlg.FileName)
            New-Item -ItemType Directory -Force $extensions | Out-Null
            Copy-Item $dlg.FileName (Join-Path $extensions $name) -Force
            Unblock-File (Join-Path $extensions $name) -ErrorAction SilentlyContinue
            $state = Read-RpaState $stateFile
            $state.packages[[IO.Path]::GetFileNameWithoutExtension($name)] = [pscustomobject]@{ version = "local"; files = @($name); pinned = $true; installed_at = (Get-Date).ToString("s") }
            $o = [ordered]@{ packages = $state.packages; set = $state.set; updated = (Get-Date).ToString("s") }
            [IO.File]::WriteAllText($stateFile, ($o | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))
            $status.Text = "$name copied for testing (pinned). Use Uninstall or Follow set when done."
        }
    } catch { Show-Message $_.Exception.Message "Error" }
    Refresh-List
})
[void](New-Button "Update all (sync set)" 684 378 145 {
    if (-not (Require-Closed)) { return }
    try { $res = Sync-RpaSet -Feed $PackageFeed -Channel $Channel -Extensions $extensions -StateFile $stateFile -Log { param($m) }; $status.Text = "Set $Channel $($res.Set.Version): $($res.Changed.Count) change(s). Pinned packages kept." }
    catch { Show-Message $_.Exception.Message "Error" }
    Refresh-List
})
[void](New-Button "Refresh" 14 415 90 { Refresh-List })

$form.Add_Shown({ Refresh-List })
[void]$form.ShowDialog()
