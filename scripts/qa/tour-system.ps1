<#
.SYNOPSIS
  Scripted tour of the solar-system view; saves screenshots (desktop and 390x844 phone) to artifacts/qa/solar-system.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build -Port 9342; pwsh -NoProfile -File scripts/qa/tour-system.ps1 -Port 9342 -Tag after
#>
param(
    [int]$Port = 9333,
    [string]$Tag = 'after',
    [string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\solar-system')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp -Port $Port | Out-Null
Wait-AppReady

function Shot($name) { Start-Sleep -Milliseconds 900; Save-CdpShot (Join-Path $Out "$Tag-$name.png") | Out-Null; Write-Host "shot $Tag-$name" }
function Sys($js) { Invoke-CdpEval "AstroTool.system.$js" | Out-Null }
function WaitSystem {
    for ($i = 0; $i -lt 60; $i++) {
        if ((Invoke-CdpEval '!!(window.AstroTool && AstroTool.system && AstroTool.system.getState().bodies.length)') -eq $true) { return }
        Start-Sleep -Milliseconds 250
    }
    throw 'Solar-system view did not render'
}

function Tour($suffix) {
    Invoke-AppAction setRate @{ rate = 0 } | Out-Null
    Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
    Invoke-AppAction goto @{ page = '/' } | Out-Null
    Invoke-AppAction goto @{ page = '/solar-system' } | Out-Null
    WaitSystem
    Sys 'setView({ follow: null, cx: 0, cy: 0, cz: 0, compressed: false, pitch: 60, yaw: 0 })'
    Sys 'select(null)'
    Sys 'fitRadius(2.0)';  Shot "01-inner$suffix"
    Sys 'select("mars")';  Shot "01b-mars-selected$suffix"
    Sys 'select(null)'
    Sys 'fitRadius(6)';    Shot "02-jupiter$suffix"
    Sys 'fitRadius(45)';   Shot "03-whole$suffix"
    Sys 'setView({ compressed: true })'; Sys 'fitRadius(45)'; Shot "04-compressed$suffix"
    Sys 'setView({ compressed: false, pitch: 90, yaw: 0 })'; Sys 'fitRadius(2.0)'; Shot "05-topdown$suffix"
    Sys 'setView({ compressed: false, follow: "earth", scale: 60000, pitch: 60 })'; Shot "06-earth-moon$suffix"
    Sys 'setView({ follow: "jupiter", scale: 14000 })'; Shot "07-galilean$suffix"
    Invoke-AppAction setTime @{ utc = '-002499-06-21T12:00:00Z' } | Out-Null
    Sys 'setView({ follow: null, cx: 0, cy: 0, cz: 0, pitch: 60 })'; Sys 'fitRadius(2.0)'; Shot "08-2500bce$suffix"
    Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
}

Tour ''
Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = 390; height = 844; deviceScaleFactor = 2; mobile = $true } | Out-Null
try { Tour '-phone' } finally { Invoke-Cdp 'Emulation.clearDeviceMetricsOverride' | Out-Null }
Write-Host (Invoke-CdpEval 'JSON.stringify(AstroTool.system.getState().view)')
