<#
.SYNOPSIS
  Scripted tour of the sky view through the action layer; saves screenshots to artifacts/qa/tour.
  Each step states the goal (time, selection, view), so steps work from any app state.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build; pwsh -NoProfile -File scripts/qa/tour-sky.ps1
#>
param([string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\tour'))
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp | Out-Null
Wait-AppReady

function Shot($name) { Start-Sleep -Milliseconds 900; Save-CdpShot (Join-Path $Out "$name.png") | Out-Null; Write-Host "shot $name" }

Invoke-AppAction setLocation @{ lat = 40.7128; lon = -74.006; height = 10; name = 'New York, NY'; tz = 'America/New_York' } | Out-Null
Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
Invoke-AppAction setRate @{ rate = 0 } | Out-Null
Invoke-AppAction clearSelection | Out-Null
Invoke-AppAction setView @{ az = 180; alt = 90; fov = 185 } | Out-Null
Shot '01-allsky-night'

Invoke-AppAction setView @{ az = 150; alt = 30; fov = 100 } | Out-Null
Invoke-AppAction select @{ id = 'hip:32349'; center = $false } | Out-Null
Shot '02-sirius-selected'

Invoke-AppAction setTime @{ utc = '2026-12-04T09:00:00Z' } | Out-Null
Invoke-AppAction select @{ id = 'jupiter'; center = $true; fov = 0.6 } | Out-Null
Shot '03-jupiter-moons'

Invoke-AppAction select @{ id = 'moon'; center = $true; fov = 3 } | Out-Null
Shot '04-moon-close'

Invoke-AppAction setTime @{ utc = '2026-12-03T16:00:00Z' } | Out-Null
Invoke-AppAction clearSelection | Out-Null
Invoke-AppAction setView @{ az = 180; alt = 30; fov = 120 } | Out-Null
Shot '05-day'

Invoke-AppAction setTime @{ utc = '2026-12-03T22:10:00Z' } | Out-Null
Invoke-AppAction setView @{ az = 235; alt = 5; fov = 70 } | Out-Null
Shot '06-dusk-west'

Invoke-AppAction live | Out-Null
$state = Invoke-CdpEval 'JSON.stringify(AstroTool.sky.getState())'
Write-Host $state
