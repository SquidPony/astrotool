# Minimal Chrome DevTools Protocol client for a WebView2 page (no third-party deps).
# Dot-source, then: Connect-Cdp -Port 9333; Invoke-CdpEval 'document.title'; Save-CdpShot out.png
$script:CdpWs = $null
$script:CdpId = 0

function Connect-Cdp([int]$Port = 9333, [string]$UrlMatch = '0.0.0.1', [int]$TimeoutSec = 30) {
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $target = $null
    while (-not $target -and (Get-Date) -lt $deadline) {
        try {
            $targets = Invoke-RestMethod "http://127.0.0.1:$Port/json" -TimeoutSec 2
            $target = $targets | Where-Object { $_.type -eq 'page' -and $_.url -match [regex]::Escape($UrlMatch) } | Select-Object -First 1
        } catch { }
        if (-not $target) { Start-Sleep -Milliseconds 500 }
    }
    if (-not $target) { throw "No CDP page target matching '$UrlMatch' on port $Port" }
    $script:CdpWs = [System.Net.WebSockets.ClientWebSocket]::new()
    $script:CdpWs.Options.KeepAliveInterval = [TimeSpan]::FromSeconds(20)
    $script:CdpWs.ConnectAsync([Uri]$target.webSocketDebuggerUrl, [Threading.CancellationToken]::None).Wait()
    $target.url
}

function Invoke-Cdp([string]$Method, [hashtable]$Params = @{}, [int]$TimeoutSec = 30) {
    $id = ++$script:CdpId
    $msg = @{ id = $id; method = $Method; params = $Params } | ConvertTo-Json -Depth 20 -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($msg)
    $script:CdpWs.SendAsync([ArraySegment[byte]]::new($bytes), 'Text', $true, [Threading.CancellationToken]::None).Wait()
    $buf = [byte[]]::new(1MB)
    $cts = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds($TimeoutSec))
    while ($true) {
        $ms = [IO.MemoryStream]::new()
        do {
            $r = $script:CdpWs.ReceiveAsync([ArraySegment[byte]]::new($buf), $cts.Token).GetAwaiter().GetResult()
            $ms.Write($buf, 0, $r.Count)
        } while (-not $r.EndOfMessage)
        $resp = [Text.Encoding]::UTF8.GetString($ms.ToArray()) | ConvertFrom-Json -Depth 50
        if ($resp.id -eq $id) {
            if ($resp.error) { throw "CDP $Method error: $($resp.error.message)" }
            return $resp.result
        }
    }
}

function Invoke-CdpEval([string]$Expression) {
    $r = Invoke-Cdp 'Runtime.evaluate' @{ expression = $Expression; awaitPromise = $true; returnByValue = $true }
    if ($r.exceptionDetails) { throw "JS error: $($r.exceptionDetails.exception.description ?? $r.exceptionDetails.text)" }
    $r.result.value
}

function Save-CdpShot([string]$Path) {
    $r = Invoke-Cdp 'Page.captureScreenshot' @{ format = 'png' }
    [IO.File]::WriteAllBytes($Path, [Convert]::FromBase64String($r.data))
    $Path
}

function Disconnect-Cdp { if ($script:CdpWs) { $script:CdpWs.Dispose(); $script:CdpWs = $null } }
