<#
  RpaPackages: installs OpenRPA activity packages (NuGet .nupkg with lib/net462/*.dll) from the
  company package server (BaGetter, NuGet v3) into the OpenRPA extensions folder.
  Used by OpenRPA-Launcher.ps1 (robots follow a set) and PackageManager.ps1 (developers pick versions).
  Works in Windows PowerShell 5.1 and PowerShell 7 (the tests run it on Linux).

  Sets: RPA.Set.Pilot / RPA.Set.Stable are metapackages whose dependencies are exact versions.
  State: <state dir>\packages.json records what this module installed, so it only removes its own DLLs.
  Pinned packages (installed by hand from the Package Manager) are left alone by Sync-RpaSet.
#>

$ErrorActionPreference = "Stop"
# Windows PowerShell 5.1 otherwise writes arrays as {"value":[...],"Count":n} in ConvertTo-Json.
Remove-TypeData System.Array -ErrorAction SilentlyContinue
try { Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop } catch { }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$script:SetPrefix = "RPA.Set."

function Get-RpaSetId([string]$Channel) {
    $c = $Channel.Trim().ToLowerInvariant()
    return $script:SetPrefix + $c.Substring(0, 1).ToUpperInvariant() + $c.Substring(1)
}

function Invoke-RpaGet([string]$Url) {
    return Invoke-RestMethod -UseBasicParsing -Uri $Url -TimeoutSec 30 -Headers @{ "User-Agent" = "OpenRPA-Platform" }
}

function Get-RpaFeedPackages([string]$Feed) {
    # id, latest version, all versions, description (set packages excluded)
    $r = Invoke-RpaGet ($Feed.TrimEnd("/") + "/v3/search?take=500&prerelease=false")
    $list = @()
    foreach ($p in $r.data) {
        if ($p.id -like ($script:SetPrefix + "*")) { continue }
        $versions = @($p.versions | ForEach-Object { $_.version })
        $list += [pscustomobject]@{ Id = $p.id; Latest = $p.version; Versions = $versions; Description = $p.description }
    }
    return $list | Sort-Object Id
}

function Get-RpaVersions([string]$Feed, [string]$Id) {
    try {
        $r = Invoke-RpaGet ($Feed.TrimEnd("/") + "/v3/package/" + $Id.ToLowerInvariant() + "/index.json")
        return @($r.versions | Sort-Object { [version]$_ })
    } catch {
        if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404) { return @() }
        throw
    }
}

function Save-RpaNupkg([string]$Feed, [string]$Id, [string]$Version, [string]$Target) {
    $lid = $Id.ToLowerInvariant(); $lv = $Version.ToLowerInvariant()
    $url = $Feed.TrimEnd("/") + "/v3/package/$lid/$lv/$lid.$lv.nupkg"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $Target -TimeoutSec 120 -Headers @{ "User-Agent" = "OpenRPA-Platform" } | Out-Null
}

function Read-RpaNuspec([string]$Nupkg) {
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Nupkg)
    try {
        $entry = $zip.Entries | Where-Object { $_.FullName -notmatch "/" -and $_.Name -like "*.nuspec" } | Select-Object -First 1
        if (-not $entry) { throw "$Nupkg is not a NuGet package" }
        $reader = New-Object System.IO.StreamReader($entry.Open())
        try { [xml]$xml = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $meta = $xml.package.metadata
        $deps = @()
        foreach ($d in @($xml.GetElementsByTagName("dependency"))) {
            $deps += [pscustomobject]@{ Id = $d.GetAttribute("id"); Version = $d.GetAttribute("version").Trim("[", "]", " ") }
        }
        return [pscustomobject]@{ Id = "$($meta.id)"; Version = "$($meta.version)"; Description = "$($meta.description)"; Dependencies = $deps }
    } finally { $zip.Dispose() }
}

function Get-RpaSet([string]$Feed, [string]$Channel) {
    # Newest version of the set: @{ Id; Version; Packages = @(@{Id;Version}) }, or $null if never published.
    $id = Get-RpaSetId $Channel
    $versions = @(Get-RpaVersions $Feed $id)
    if ($versions.Count -eq 0) { return $null }
    $latest = $versions[-1]
    $tmp = [IO.Path]::GetTempFileName()
    try {
        Save-RpaNupkg $Feed $id $latest $tmp
        $n = Read-RpaNuspec $tmp
        return [pscustomobject]@{ Id = $id; Version = $latest; Note = $n.Description; Packages = $n.Dependencies }
    } finally { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
}

function Read-RpaState([string]$StateFile) {
    $state = @{ packages = @{}; set = $null }
    if (Test-Path $StateFile) {
        try {
            $j = Get-Content $StateFile -Raw | ConvertFrom-Json
            if ($j.packages) { foreach ($p in $j.packages.PSObject.Properties) { $state.packages[$p.Name] = $p.Value } }
            if ($j.set) { $state.set = $j.set }
        } catch { }
    }
    return $state
}

function Write-RpaState([string]$StateFile, $State) {
    New-Item -ItemType Directory -Force (Split-Path $StateFile) | Out-Null
    $o = [ordered]@{ packages = $State.packages; set = $State.set; updated = (Get-Date).ToString("s") }
    $json = $o | ConvertTo-Json -Depth 6
    [IO.File]::WriteAllText($StateFile, $json, (New-Object Text.UTF8Encoding($false)))
}

function Test-RpaOpenRPARunning { return [bool](Get-Process -Name "OpenRPA" -ErrorAction SilentlyContinue) }

function Install-RpaPackage {
    <# Installs one package version into Extensions (replacing the version this module installed before). #>
    param(
        [Parameter(Mandatory = $true)][string]$Feed,
        [Parameter(Mandatory = $true)][string]$Id,
        [Parameter(Mandatory = $true)][string]$Version,
        [Parameter(Mandatory = $true)][string]$Extensions,
        [Parameter(Mandatory = $true)][string]$StateFile,
        [switch]$Pin,
        [string]$Nupkg = ""
    )
    $work = Join-Path ([IO.Path]::GetTempPath()) ("rpa-pkg-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force $work | Out-Null
    try {
        $file = Join-Path $work "p.nupkg"
        if ($Nupkg) { Copy-Item $Nupkg $file } else { Save-RpaNupkg $Feed $Id $Version $file }
        $zip = [System.IO.Compression.ZipFile]::OpenRead($file)
        $dlls = @()
        try {
            New-Item -ItemType Directory -Force $Extensions | Out-Null
            $entries = @($zip.Entries | Where-Object { $_.FullName -match '^lib/net4[0-9]*/[^/]+\.dll$' })
            if ($entries.Count -eq 0) { throw "$Id $Version has no lib/net4x/*.dll" }
            $state = Read-RpaState $StateFile
            $old = $state.packages[$Id]
            if ($old -and $old.files) {
                foreach ($f in @($old.files)) { Remove-Item (Join-Path $Extensions $f) -Force -ErrorAction SilentlyContinue }
            }
            foreach ($e in $entries) {
                $dest = Join-Path $Extensions $e.Name
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $dest, $true)
                # Files from the network carry a "downloaded" mark; .NET refuses to load such DLLs (Windows only).
                if ($env:OS -eq "Windows_NT") { try { Unblock-File -Path $dest } catch { } }
                $dlls += $e.Name
            }
        } finally { $zip.Dispose() }
        $state = Read-RpaState $StateFile
        $state.packages[$Id] = [pscustomobject]@{ version = $Version; files = $dlls; pinned = [bool]$Pin; installed_at = (Get-Date).ToString("s") }
        Write-RpaState $StateFile $state
        return $dlls
    } finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
}

function Uninstall-RpaPackage {
    param(
        [Parameter(Mandatory = $true)][string]$Id,
        [Parameter(Mandatory = $true)][string]$Extensions,
        [Parameter(Mandatory = $true)][string]$StateFile
    )
    $state = Read-RpaState $StateFile
    $old = $state.packages[$Id]
    if ($old -and $old.files) { foreach ($f in @($old.files)) { Remove-Item (Join-Path $Extensions $f) -Force -ErrorAction SilentlyContinue } }
    $state.packages.Remove($Id)
    Write-RpaState $StateFile $state
}

function Set-RpaPin {
    param([string]$Id, [bool]$Pinned, [string]$StateFile)
    $state = Read-RpaState $StateFile
    if ($state.packages[$Id]) { $state.packages[$Id].pinned = $Pinned; Write-RpaState $StateFile $state }
}

function Sync-RpaSet {
    <#
      Makes Extensions match the newest set of the channel: installs missing packages, changes
      versions (up or down, so a set rollback rolls robots back), removes packages this module
      installed that left the set. Pinned packages are skipped. Nothing changes while OpenRPA runs.
      Returns @{ Changed = @(...); Pending = $bool; Set = <set> }.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Feed,
        [Parameter(Mandatory = $true)][string]$Channel,
        [Parameter(Mandatory = $true)][string]$Extensions,
        [Parameter(Mandatory = $true)][string]$StateFile,
        [scriptblock]$Log = { param($m) Write-Host $m }
    )
    $set = Get-RpaSet $Feed $Channel
    if (-not $set) { & $Log "Set $(Get-RpaSetId $Channel) not found on $Feed (nothing published yet)"; return [pscustomobject]@{ Changed = @(); Pending = $false; Set = $null } }
    & $Log ("Set {0} {1}: {2}" -f $set.Id, $set.Version, (($set.Packages | ForEach-Object { "$($_.Id) $($_.Version)" }) -join ", "))
    $state = Read-RpaState $StateFile
    $plan = @()
    foreach ($p in $set.Packages) {
        $have = $state.packages[$p.Id]
        if ($have -and $have.pinned) { & $Log "  $($p.Id): pinned at $($have.version), set wants $($p.Version) (skipped)"; continue }
        if (-not $have -or $have.version -ne $p.Version -or -not (Test-Path (Join-Path $Extensions ("" + @($have.files)[0])))) {
            $plan += [pscustomobject]@{ Action = "install"; Id = $p.Id; Version = $p.Version; From = $(if ($have) { $have.version } else { "" }) }
        }
    }
    $wanted = @($set.Packages | ForEach-Object { $_.Id })
    foreach ($name in @($state.packages.Keys)) {
        $have = $state.packages[$name]
        if ($wanted -notcontains $name -and -not $have.pinned) { $plan += [pscustomobject]@{ Action = "remove"; Id = $name; Version = ""; From = $have.version } }
    }
    if ($plan.Count -eq 0) { & $Log "Packages are up to date."; $state.set = [pscustomobject]@{ channel = $Channel; version = $set.Version }; Write-RpaState $StateFile $state; return [pscustomobject]@{ Changed = @(); Pending = $false; Set = $set } }
    if (Test-RpaOpenRPARunning) {
        & $Log ("{0} change(s) waiting: OpenRPA is running and holds the DLLs. Close OpenRPA (also from the tray)." -f $plan.Count)
        return [pscustomobject]@{ Changed = @(); Pending = $true; Set = $set }
    }
    $done = @()
    foreach ($step in $plan) {
        if ($step.Action -eq "install") {
            Install-RpaPackage -Feed $Feed -Id $step.Id -Version $step.Version -Extensions $Extensions -StateFile $StateFile | Out-Null
            & $Log ("  {0}: {1} -> {2}" -f $step.Id, $(if ($step.From) { $step.From } else { "(none)" }), $step.Version)
        } else {
            Uninstall-RpaPackage -Id $step.Id -Extensions $Extensions -StateFile $StateFile
            & $Log ("  {0}: {1} removed (no longer in the set)" -f $step.Id, $step.From)
        }
        $done += $step
    }
    $state = Read-RpaState $StateFile
    $state.set = [pscustomobject]@{ channel = $Channel; version = $set.Version }
    Write-RpaState $StateFile $state
    return [pscustomobject]@{ Changed = $done; Pending = $false; Set = $set }
}

function Set-RpaNuGetSource {
    <#
      Adds (or updates) the company package server in the user's NuGet.Config, so OpenRPA's own
      project Package Manager ("Open project" > project > Open package manager) lists our packages.
      Default file: %APPDATA%\NuGet\NuGet.Config. Returns $true when the file changed.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Feed,
        [string]$Name = "RPA Packages",
        [string]$ConfigFile = ""
    )
    if (-not $ConfigFile) { $ConfigFile = Join-Path $env:APPDATA "NuGet\NuGet.Config" }
    $url = $Feed.TrimEnd("/") + "/v3/index.json"
    if (Test-Path $ConfigFile) { [xml]$xml = Get-Content $ConfigFile -Raw }
    else { [xml]$xml = '<?xml version="1.0" encoding="utf-8"?><configuration><packageSources /></configuration>' }
    if (-not $xml.configuration) { throw "$ConfigFile has no <configuration>" }
    $sources = $xml.configuration.SelectSingleNode("packageSources")
    if (-not $sources) { $sources = $xml.CreateElement("packageSources"); [void]$xml.configuration.AppendChild($sources) }
    $existing = $sources.SelectSingleNode("add[@key='$Name']")
    if ($existing -and $existing.GetAttribute("value") -eq $url) { return $false }
    if (-not $existing) {
        $existing = $xml.CreateElement("add")
        $existing.SetAttribute("key", $Name)
        [void]$sources.AppendChild($existing)
    }
    $existing.SetAttribute("value", $url)
    $existing.SetAttribute("protocolVersion", "3")
    # Newer NuGet refuses plain-HTTP sources unless this is set (an internal server without TLS).
    if ($url -like "http://*") { $existing.SetAttribute("allowInsecureConnections", "true") } else { $existing.RemoveAttribute("allowInsecureConnections") }
    New-Item -ItemType Directory -Force (Split-Path $ConfigFile) | Out-Null
    $settings = New-Object System.Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.Encoding = New-Object Text.UTF8Encoding($false)
    $writer = [System.Xml.XmlWriter]::Create($ConfigFile, $settings)
    try { $xml.Save($writer) } finally { $writer.Dispose() }
    return $true
}

Export-ModuleMember -Function Set-RpaNuGetSource, Get-RpaSetId, Get-RpaFeedPackages, Get-RpaVersions, Get-RpaSet, Read-RpaNuspec, Read-RpaState,
    Install-RpaPackage, Uninstall-RpaPackage, Set-RpaPin, Sync-RpaSet, Test-RpaOpenRPARunning
