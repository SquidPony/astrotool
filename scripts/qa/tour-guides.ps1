<#
.SYNOPSIS
  Run every guided tour (AstroTool/Tours/tours.json) step by step through the action layer and screenshot each
  step into artifacts/qa/tours, with the page text of each step in steps.txt so caption numbers can be checked
  against what the app shows. Fails if any step reports an error.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build -Port 9343
  pwsh -NoProfile -File scripts/qa/tour-guides.ps1 -Port 9343
  pwsh -NoProfile -File scripts/qa/tour-guides.ps1 -Port 9343 -Phone -Tour sirius-memphis   # 390x844 viewport
#>
param(
    [int]$Port = 9333,
    [string]$Tour,            # one tour id; default all
    [switch]$Phone,           # emulate a phone-sized viewport (shots get a -phone suffix)
    [string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\tours')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp -Port $Port | Out-Null
Wait-AppReady

# Tour steps at ancient epochs can take many seconds on a busy machine: allow more than cdp.ps1's 30 s.
function Invoke-TourAction([hashtable]$ArgsTable) {
    $json = ($ArgsTable | ConvertTo-Json -Compress -Depth 5)
    $r = Invoke-Cdp 'Runtime.evaluate' @{ expression = "AstroTool.actions.run('tour', $json).then(r => JSON.stringify(r))"; awaitPromise = $true; returnByValue = $true } 240
    $v = $r.result.value | ConvertFrom-Json
    if (-not $v.ok) { throw "tour $json failed: $($v.error)" }
    $v.result
}

$suffix = ''
if ($Phone) {
    Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = 390; height = 844; deviceScaleFactor = 2; mobile = $true } | Out-Null
    $suffix = '-phone'
}
$log = Join-Path $Out "steps$suffix.txt"
Set-Content $log "Guided tours, $(Get-Date -Format s)"
$failed = 0

try {
    # The tour list page itself.
    Invoke-TourAction @{ cmd = 'close' } | Out-Null
    Invoke-AppAction goto @{ page = '/tours' } | Out-Null
    Start-Sleep -Milliseconds 600
    Save-CdpShot (Join-Path $Out "00-tour-list$suffix.png") | Out-Null

    $before = Invoke-AppAction state
    $tours = Invoke-TourAction @{ cmd = 'list' }
    if ($Tour) { $tours = $tours | Where-Object { $_.id -eq $Tour } }
    $n = 0
    foreach ($t in $tours) {
        $n++
        for ($i = 0; $i -lt $t.steps; $i++) {
            $s = if ($i -eq 0) { Invoke-TourAction @{ cmd = 'start'; id = $t.id } } else { Invoke-TourAction @{ cmd = 'next' } }
            Start-Sleep -Milliseconds 1500
            $name = '{0:00}-{1}-{2:00}{3}' -f $n, $t.id, ($i + 1), $suffix
            Save-CdpShot (Join-Path $Out "$name.png") | Out-Null
            $text = Invoke-CdpEval "document.querySelector('.astro-main').innerText"
            Add-Content $log "`n===== $name : $($s.title)`n$($s.text)`n----- page`n$text"
            if ($s.error) { $failed++; Write-Host "FAIL $name : $($s.error)" } else { Write-Host "ok   $name : $($s.title)" }
        }
        # Going back must rebuild the earlier step's state (place, time, layers) from any later one.
        $back = Invoke-TourAction @{ cmd = 'goto'; step = 1 }
        Start-Sleep -Milliseconds 1200
        Save-CdpShot (Join-Path $Out ('{0:00}-{1}-back-to-02{2}.png' -f $n, $t.id, $suffix)) | Out-Null
        if ($back.error) { $failed++; Write-Host "FAIL $($t.id) back: $($back.error)" }
        Invoke-TourAction @{ cmd = 'close' } | Out-Null
    }

    # Closing a tour must put the user's place, clock and calendar back.
    $after = Invoke-AppAction state
    if ($after.location.name -ne $before.location.name -or $after.live -ne $before.live) {
        $failed++; Write-Host "FAIL restore: was $($before.location.name) live=$($before.live), now $($after.location.name) live=$($after.live)"
    } else { Write-Host "ok   restored to $($after.location.name), live=$($after.live)" }
}
finally {
    if ($Phone) { Invoke-Cdp 'Emulation.clearDeviceMetricsOverride' | Out-Null }
    Disconnect-Cdp
}
if ($failed) { throw "$failed tour step(s) failed; see $log" }
"Shots and step text in $Out"
