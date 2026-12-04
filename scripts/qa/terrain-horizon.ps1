<#
.SYNOPSIS
  QA for the terrain horizon: computes the skyline at a hilly site (Pueblo Bonito, Chaco Canyon) through the
  computeHorizon action, then shows Settings (progress, preview) and the sky with the skyline. Shots in
  artifacts/qa/terrain.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build -Port 9353; pwsh -NoProfile -File scripts/qa/terrain-horizon.ps1 -Port 9353
#>
param([int]$Port = 9333, [string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\terrain'))
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp -Port $Port | Out-Null
Wait-AppReady

function Shot($name) { Start-Sleep -Milliseconds 900; Save-CdpShot (Join-Path $Out "$name.png") | Out-Null; Write-Host "shot $name" }
function ScrollTo($selector) { Invoke-CdpEval "document.querySelector('$selector')?.scrollIntoView({block:'start'}); true" | Out-Null }

Invoke-AppAction setLocation @{ lat = 36.0604; lon = -107.9614; height = 1870; name = 'Pueblo Bonito, Chaco Canyon'; tz = 'America/Denver' } | Out-Null
Invoke-AppAction goto @{ page = '/settings' } | Out-Null
Start-Sleep -Milliseconds 600
Invoke-CdpEval "document.querySelector('details.terrain').open = true; true" | Out-Null
ScrollTo 'details.terrain'
Shot '01-settings-before'

# Start the computation without waiting, catch the progress bar, then wait for the result.
Invoke-CdpEval "window.__terrain = AstroTool.actions.run('computeHorizon', {distanceKm: 50, detail: 'fine'}); true" | Out-Null
Start-Sleep -Milliseconds 1500
ScrollTo 'details.terrain'
Shot '02-settings-progress'
$r = Invoke-Cdp 'Runtime.evaluate' @{ expression = 'window.__terrain.then(r => JSON.stringify(r))'; awaitPromise = $true; returnByValue = $true } -TimeoutSec 300
$res = $r.result.value | ConvertFrom-Json
if (-not $res.ok) { throw "computeHorizon failed: $($res.error)" }
Write-Host ($res.result | ConvertTo-Json -Compress)
ScrollTo '.t-preview'
Shot '03-settings-result'

# Sky: the canyon's north wall and the south-east skyline at winter solstice sunrise.
Invoke-AppAction setLocalTime @{ year = 2026; month = 12; day = 21; hour = 7; minute = 40 } | Out-Null
Invoke-AppAction clearSelection | Out-Null
Invoke-AppAction setView @{ az = 120; alt = 4; fov = 110 } | Out-Null
Shot '04-sky-solstice-sunrise-se'
Invoke-AppAction setLocalTime @{ year = 2026; month = 12; day = 21; hour = 19; minute = 0 } | Out-Null
Invoke-AppAction setView @{ az = 0; alt = 10; fov = 120 } | Out-Null
Shot '05-sky-north-canyon-wall'
