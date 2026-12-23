<#
  Puts plugin build outputs into the app folder and fixes OpenRPA.exe.config so every shared
  dependency loads.

  Why: OpenRPA and each plugin were built into one folder, one after the other, so a shared DLL
  such as System.Memory.dll ended up as whichever version the last plugin copied, and
  OpenRPA.exe.config had no binding redirect for it. Opening the designer then failed with
  "Could not load file or assembly 'System.Memory, Version=4.0.1.1 ...' manifest definition does
  not match".

  What it does:
  1. Copies each plugin folder into the app folder. When both have the same assembly, the higher
     assembly version (then file version) wins; other files the app already has are kept.
  2. Writes a binding redirect (0.0.0.0-<version> -> <version>) into each .exe.config in the app
     folder for every strong-named assembly there, replacing any existing redirect for that name.
  3. Lists references to a higher version than the one shipped (a redirect then goes down; the
     build still passes, but those are worth a look).

  Run with Windows PowerShell (it reads references with ReflectionOnlyLoadFrom):
    powershell -NoProfile -ExecutionPolicy Bypass -File Merge-AppFolder.ps1 -AppDir out\app -PluginDir "out\plugins\A;out\plugins\B"
#>
param(
  [Parameter(Mandatory = $true)][string]$AppDir,
  [string]$PluginDir = ''   # plugin build folders, separated by ';'
)
$ErrorActionPreference = 'Stop'
$AppDir = (Resolve-Path $AppDir).Path

function Get-AsmName([string]$path) {
  try { return [Reflection.AssemblyName]::GetAssemblyName($path) } catch { return $null }
}
function Get-FileVer([string]$path) {
  try {
    $v = (Get-Item $path).VersionInfo
    return New-Object Version $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart, $v.FilePrivatePart
  } catch { return New-Object Version 0, 0, 0, 0 }
}
function Get-Token([Reflection.AssemblyName]$n) {
  $t = $n.GetPublicKeyToken()
  if (-not $t -or $t.Length -eq 0) { return $null }
  return (($t | ForEach-Object { $_.ToString('x2') }) -join '')
}

# 1. Merge plugin folders
$replaced = @()
foreach ($dir in ($PluginDir -split ';' | Where-Object { $_ })) {
  if (-not (Test-Path $dir)) { Write-Output "::warning title=Merge plugins::$dir not found"; continue }
  $root = (Resolve-Path $dir).Path.TrimEnd('\') + '\'
  foreach ($f in Get-ChildItem $root -Recurse -File) {
    $rel = $f.FullName.Substring($root.Length)
    $dest = Join-Path $AppDir $rel
    if (-not (Test-Path $dest)) {
      New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
      Copy-Item $f.FullName $dest
      continue
    }
    if ($f.Extension -notin '.dll', '.exe') { continue }
    $src = Get-AsmName $f.FullName; $dst = Get-AsmName $dest
    if (-not $src -or -not $dst) { continue }
    $newer = ($src.Version -gt $dst.Version) -or
             ($src.Version -eq $dst.Version -and (Get-FileVer $f.FullName) -gt (Get-FileVer $dest))
    if ($newer) {
      Copy-Item $f.FullName $dest -Force
      $replaced += "$rel $($dst.Version) -> $($src.Version)"
    }
  }
}
if ($replaced) { Write-Output "Replaced with a higher version from a plugin:"; $replaced | ForEach-Object { Write-Output "  $_" } }

# 2. Strong-named assemblies shipped in the app folder (top level, where OpenRPA.exe probes)
$shipped = @{}
foreach ($f in Get-ChildItem $AppDir -File | Where-Object { $_.Extension -in '.dll', '.exe' }) {
  $n = Get-AsmName $f.FullName
  if (-not $n) { continue }
  $token = Get-Token $n
  if (-not $token) { continue }
  $culture = if ($n.CultureInfo -and $n.CultureInfo.Name) { $n.CultureInfo.Name } else { 'neutral' }
  $shipped[$n.Name] = [pscustomobject]@{ Name = $n.Name; Version = $n.Version; Token = $token; Culture = $culture; File = $f.Name }
}

$ns = 'urn:schemas-microsoft-com:asm.v1'
foreach ($exe in Get-ChildItem $AppDir -File -Filter *.exe) {
  if (-not (Get-AsmName $exe.FullName)) { continue }   # native exe
  $configPath = "$($exe.FullName).config"
  $xml = New-Object Xml.XmlDocument
  $xml.PreserveWhitespace = $false
  if (Test-Path $configPath) { $xml.Load($configPath) } else { $xml.LoadXml('<?xml version="1.0" encoding="utf-8"?><configuration/>') }
  $cfg = $xml.DocumentElement
  $runtime = $cfg.SelectSingleNode('runtime')
  if (-not $runtime) { $runtime = $cfg.AppendChild($xml.CreateElement('runtime')) }
  # A bindingRedirect directly under <runtime> is not valid; drop it.
  foreach ($stray in @($runtime.SelectNodes('bindingRedirect'))) { [void]$runtime.RemoveChild($stray) }
  $mgr = New-Object Xml.XmlNamespaceManager $xml.NameTable
  $mgr.AddNamespace('b', $ns)
  $binding = $runtime.SelectSingleNode('b:assemblyBinding', $mgr)
  if (-not $binding) { $binding = $runtime.AppendChild($xml.CreateElement('assemblyBinding', $ns)) }

  $count = 0
  foreach ($a in $shipped.Values | Sort-Object Name) {
    if ($a.File -eq $exe.Name) { continue }
    foreach ($old in @($binding.SelectNodes("b:dependentAssembly[b:assemblyIdentity[@name='$($a.Name)']]", $mgr))) { [void]$binding.RemoveChild($old) }
    $dep = $xml.CreateElement('dependentAssembly', $ns)
    $id = $xml.CreateElement('assemblyIdentity', $ns)
    $id.SetAttribute('name', $a.Name); $id.SetAttribute('publicKeyToken', $a.Token); $id.SetAttribute('culture', $a.Culture)
    $redir = $xml.CreateElement('bindingRedirect', $ns)
    $redir.SetAttribute('oldVersion', "0.0.0.0-$($a.Version)"); $redir.SetAttribute('newVersion', "$($a.Version)")
    [void]$dep.AppendChild($id); [void]$dep.AppendChild($redir); [void]$binding.AppendChild($dep)
    $count++
  }
  $settings = New-Object Xml.XmlWriterSettings
  $settings.Indent = $true; $settings.Encoding = New-Object Text.UTF8Encoding $false
  $w = [Xml.XmlWriter]::Create($configPath, $settings)
  try { $xml.Save($w) } finally { $w.Close() }
  Write-Output "$($exe.Name).config: $count binding redirects"
}

# 3. References to a version higher than the one shipped
$down = @{}
foreach ($f in Get-ChildItem $AppDir -File | Where-Object { $_.Extension -in '.dll', '.exe' }) {
  if (-not (Get-AsmName $f.FullName)) { continue }
  try { $refs = [Reflection.Assembly]::ReflectionOnlyLoadFrom($f.FullName).GetReferencedAssemblies() } catch { continue }
  foreach ($r in $refs) {
    $s = $shipped[$r.Name]
    if ($s -and $r.Version -gt $s.Version) { $down["$($r.Name) $($r.Version) (shipped $($s.Version))"] += @($f.Name) }
  }
}
foreach ($k in $down.Keys | Sort-Object) {
  Write-Output ("::warning title=Older assembly shipped::" + $k + " is referenced by " + (($down[$k] | Select-Object -Unique) -join ', '))
}
exit 0
