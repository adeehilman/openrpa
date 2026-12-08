# RPA Challenge over the Chrome DevTools Protocol (CDP), for Windows PowerShell 5.1.
# Started by RPAChallenge_CDP.xaml; needs no admin rights and no browser extension.
# Works with Chrome, Edge, Chrome Headless Shell (portable zip) and Lightpanda.
param(
    [Parameter(Mandatory = $true)][string]$Csv,
    [Parameter(Mandatory = $true)][string]$Result,
    [string]$Url = 'https://rpachallenge.azurewebsites.net/',
    [string]$Browser = 'chrome',
    [string]$BrowserPath = '',
    [string]$Cdp = 'http://127.0.0.1:9222'
)
$ErrorActionPreference = 'Stop'
$READY = 'document.readyState === ''complete'' && Array.prototype.some.call(document.querySelectorAll(''button''), function(b){ return (b.textContent || '''').trim().toLowerCase() === ''start''; })'
$START = '(function(){ var b = Array.prototype.filter.call(document.querySelectorAll(''button''), function(x){ return (x.textContent || '''').trim().toLowerCase() === ''start''; }); if (b.length) { b[0].click(); return true; } return false; })()'
$FILL = '(function(d){ d.role = d.roleincompany; d.phone = d.phonenumber; var n = 0; var inputs = document.querySelectorAll(''form input''); for (var i = 0; i < inputs.length; i++) { var el = inputs[i]; if (el.type === ''submit'') continue; var lab = el.parentElement ? el.parentElement.textContent : ''''; var key = (lab || '''').toLowerCase().replace(/[^a-z]/g, ''''); var alt = (el.getAttribute(''ng-reflect-name'') || '''').toLowerCase().replace(/^label/, ''''); var v = d[key]; if (v === undefined) { v = d[alt]; } if (v !== undefined) { el.value = v; el.dispatchEvent(new Event(''input'', { bubbles: true })); n++; } } var btn = document.querySelector(''input[type=submit]''); if (btn) { btn.click(); } return n; })'
$RESULT_JS = '(function(){ var m = document.querySelector(''.message2'') || document.querySelector(''.congratulations''); return (m && m.textContent.trim()) ? m.textContent.trim() : document.body.textContent.replace(/\s+/g, '' '').substring(0, 400); })()'

$rounds = 0
$message = ''
$ok = $false
$ws = $null
$script:msgId = 0
$script:sessionId = $null

function Get-WsUrl {
    try {
        $wc = New-Object System.Net.WebClient
        $wc.Proxy = $null
        $wc.Encoding = [System.Text.Encoding]::UTF8
        return ($wc.DownloadString($Cdp + '/json/version') | ConvertFrom-Json).webSocketDebuggerUrl
    } catch {
        return $null
    }
}

function Send-Cdp([string]$Method, [hashtable]$Params) {
    $script:msgId++
    $myId = $script:msgId
    if ($null -eq $Params) { $Params = @{} }
    $req = @{ id = $myId; method = $Method; params = $Params }
    if ($script:sessionId) { $req.sessionId = $script:sessionId }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($req | ConvertTo-Json -Compress -Depth 10))
    $segment = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $bytes)
    $ws.SendAsync($segment, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, [System.Threading.CancellationToken]::None).Wait()
    $buffer = New-Object byte[] 65536
    while ($true) {
        $ms = New-Object System.IO.MemoryStream
        do {
            $inSegment = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $buffer)
            $task = $ws.ReceiveAsync($inSegment, [System.Threading.CancellationToken]::None)
            if (-not $task.Wait(30000)) { throw ('No answer from the browser to ' + $Method) }
            $res = $task.Result
            $ms.Write($buffer, 0, $res.Count)
        } until ($res.EndOfMessage)
        $answer = $null
        try { $answer = [System.Text.Encoding]::UTF8.GetString($ms.ToArray()) | ConvertFrom-Json } catch { continue }
        if ($null -ne $answer.id -and [int]$answer.id -eq $myId) {
            if ($answer.error) { throw ($Method + ' failed: ' + ($answer.error | ConvertTo-Json -Compress)) }
            return $answer.result
        }
    }
}

function Invoke-Js([string]$Js) {
    $r = Send-Cdp 'Runtime.evaluate' @{ expression = $Js; returnByValue = $true }
    if ($r.exceptionDetails) { throw ('JavaScript error: ' + ($r.exceptionDetails | ConvertTo-Json -Compress -Depth 5)) }
    return $r.result.value
}

try {
    $Cdp = $Cdp.TrimEnd('/')
    $rows = @(Import-Csv -LiteralPath $Csv -Delimiter "`t")

    $wsUrl = Get-WsUrl
    if (-not $wsUrl) {
        if ($BrowserPath) {
            $exe = [Environment]::ExpandEnvironmentVariables($BrowserPath.Trim('"'))
            if (-not (Test-Path -LiteralPath $exe)) { throw ('browserpath not found: ' + $exe) }
        } else {
            $exe = $Browser.Trim().ToLower()
            if ($exe -eq 'edge') { $exe = 'msedge' }
            if ($exe -eq 'lightpanda') { throw ('Lightpanda is not answering at ' + $Cdp + '. Start it first.') }
        }
        $port = ([Uri]$Cdp).Port
        $profileDir = Join-Path $env:TEMP ('openrpa-cdp-' + [System.IO.Path]::GetFileNameWithoutExtension($exe))
        $browserArgs = @('--remote-debugging-port=' + $port, ('--user-data-dir="' + $profileDir + '"'), '--no-first-run', '--no-default-browser-check', 'about:blank')
        Start-Process -FilePath $exe -ArgumentList $browserArgs | Out-Null
        for ($i = 0; ($i -lt 40) -and (-not $wsUrl); $i++) {
            Start-Sleep -Milliseconds 500
            $wsUrl = Get-WsUrl
        }
        if (-not $wsUrl) { throw ($exe + ' did not open its debugging port ' + $port + ' (a Group Policy may block remote debugging)') }
    }
    # Keep the host we connected to (Lightpanda reports its own host name).
    $wsUri = [Uri]$wsUrl
    $baseUri = [Uri]$Cdp
    $wsUrl = 'ws://' + $baseUri.Host + ':' + $baseUri.Port + $wsUri.PathAndQuery

    $ws = New-Object System.Net.WebSockets.ClientWebSocket
    $ws.ConnectAsync([Uri]$wsUrl, [System.Threading.CancellationToken]::None).Wait()

    $target = Send-Cdp 'Target.createTarget' @{ url = 'about:blank' }
    $attached = Send-Cdp 'Target.attachToTarget' @{ targetId = $target.targetId; flatten = $true }
    $script:sessionId = $attached.sessionId
    Send-Cdp 'Page.navigate' @{ url = $Url } | Out-Null

    $ready = $false
    for ($i = 0; ($i -lt 60) -and (-not $ready); $i++) {
        Start-Sleep -Milliseconds 500
        try { $ready = ((Invoke-Js $READY) -eq $true) } catch { }
    }
    if (-not $ready) { throw ('The challenge page did not load (no Start button after 30 s): ' + $Url) }
    if ((Invoke-Js $START) -ne $true) { throw 'Start button not found' }
    Start-Sleep -Milliseconds 300

    foreach ($row in $rows) {
        $props = @($row.PSObject.Properties)
        if ($props.Count -eq 0 -or [string]::IsNullOrWhiteSpace([string]$props[0].Value)) { continue }
        $values = [ordered]@{}
        foreach ($p in $props) {
            $k = $p.Name.ToLower() -replace '[^a-z]', ''
            if ($k) { $values[$k] = ([string]$p.Value).Trim() }
        }
        $filled = Invoke-Js ($FILL + '(' + ($values | ConvertTo-Json -Compress) + ')')
        if ($filled -ne 7) { throw ('Round ' + ($rounds + 1) + ': only ' + $filled + ' of 7 fields filled') }
        $rounds++
        Start-Sleep -Milliseconds 200
    }
    Start-Sleep -Seconds 1
    $message = [string](Invoke-Js $RESULT_JS)
    $ok = $true
} catch {
    $message = 'ERROR: ' + $_.Exception.Message
} finally {
    if ($ws) { try { $ws.Dispose() } catch { } }
}
$text = [string]$rounds + ' rounds submitted. ' + $message
Write-Output $text
[System.IO.File]::WriteAllText($Result, $text, (New-Object System.Text.UTF8Encoding $false))
if ($ok) { exit 0 } else { exit 1 }
