<#
.SYNOPSIS
  Fixed set of sky-view scenes for judging the renderer's look (before/after pairs): night all-sky, night south,
  twilight, day, Stonehenge 2500 BCE solstice sunrise with archaeo lines and a skyline, Jupiter close-up, and
  phone-size (390x844) versions. Saves <Out>/<Tag>-<scene>.png.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build -Port 9341
  pwsh -NoProfile -File scripts/qa/look-sky.ps1 -Port 9341 -Tag after
#>
param(
    [int]$Port = 9333,
    [string]$Tag = 'after',
    [string[]]$Only = @(),
    [string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\sky-look')
)
$ErrorActionPreference = 'Stop'
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp -Port $Port | Out-Null
Wait-AppReady

function Shot($name) {
    Start-Sleep -Milliseconds 900
    Save-CdpShot (Join-Path $Out "$Tag-$name.png") | Out-Null
    Write-Host "shot $Tag-$name"
}
function DrawMs {
    Invoke-CdpEval '(() => { const s = AstroTool.sky; if (!s._drawNow) return "n/a"; const t0 = performance.now(); let n = 0; while (performance.now() - t0 < 1000) { s._drawNow(); n++; } return (1000 / n).toFixed(2); })()'
}
function Want($name) { $Only.Count -eq 0 -or $Only -contains $name }
function NewYork {
    Invoke-AppAction setLocation @{ lat = 40.7128; lon = -74.006; height = 10; name = 'New York, NY'; tz = 'America/New_York' } | Out-Null
}
# A made-up skyline used only to exercise the measured-horizon drawing in QA shots (not survey data).
$testSkyline = @"
0,0.4
20,0.9
35,1.6
44,0.9
50,0.6
58,1.1
70,2.4
85,1.2
110,0.5
180,0.2
250,1.0
300,2.0
340,0.7
"@
function Stonehenge {
    Invoke-AppAction setLocation @{ lat = 51.1789; lon = -1.8262; height = 100; name = 'Stonehenge, England'; tz = 'Europe/London' } | Out-Null
    Invoke-AppAction setTime @{ utc = '-2499-07-01T03:53:00Z (Julian)' } | Out-Null
    Invoke-AppAction setHorizon @{ text = $testSkyline } | Out-Null
    Invoke-AppAction layer @{ name = 'archaeo'; value = $true } | Out-Null
    Invoke-AppAction setView @{ az = 52; alt = 6; fov = 42 } | Out-Null
}
function StonehengeOff {
    Invoke-AppAction layer @{ name = 'archaeo'; value = $false } | Out-Null
    Invoke-AppAction setHorizon @{ text = '' } | Out-Null
}

Invoke-AppAction setRate @{ rate = 0 } | Out-Null
Invoke-AppAction clearSelection | Out-Null
Invoke-AppAction layer @{ name = 'archaeo'; value = $false } | Out-Null
NewYork

if (Want 'night-allsky') {
    Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 180; alt = 90; fov = 185 } | Out-Null
    Shot 'night-allsky'
}
if (Want 'night-south') {
    Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 150; alt = 30; fov = 100 } | Out-Null
    Shot 'night-south'
}
if (Want 'night-orion') {
    Invoke-AppAction setTime @{ utc = '2026-12-04T05:00:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 165; alt = 42; fov = 35 } | Out-Null
    Shot 'night-orion'
}
if (Want 'twilight') {
    Invoke-AppAction setTime @{ utc = '2026-12-03T22:00:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 235; alt = 12; fov = 80 } | Out-Null
    Shot 'twilight'
}
if (Want 'sunset') {
    Invoke-AppAction setTime @{ utc = '2026-12-03T21:24:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 240; alt = 10; fov = 70 } | Out-Null
    Shot 'sunset'
}
if (Want 'day') {
    Invoke-AppAction setTime @{ utc = '2026-12-03T16:00:00Z' } | Out-Null
    Invoke-AppAction setView @{ az = 180; alt = 30; fov = 120 } | Out-Null
    Shot 'day'
}
if (Want 'stonehenge') {
    Stonehenge
    Shot 'stonehenge'
    StonehengeOff
    NewYork
}
if (Want 'jupiter') {
    Invoke-AppAction setTime @{ utc = '2026-12-04T09:00:00Z' } | Out-Null
    Invoke-AppAction select @{ id = 'jupiter'; center = $true; fov = 0.6 } | Out-Null
    Start-Sleep -Milliseconds 800
    Shot 'jupiter'
    Invoke-AppAction clearSelection | Out-Null
}
if (Want 'moon') {
    Invoke-AppAction setTime @{ utc = '2026-12-04T09:00:00Z' } | Out-Null
    Invoke-AppAction select @{ id = 'moon'; center = $true; fov = 3 } | Out-Null
    Start-Sleep -Milliseconds 800
    Shot 'moon'
    Invoke-AppAction clearSelection | Out-Null
}
if (Want 'phone') {
    Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = 390; height = 844; deviceScaleFactor = 3; mobile = $true } | Out-Null
    try {
        Start-Sleep -Milliseconds 600
        Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
        Invoke-AppAction setView @{ az = 150; alt = 35; fov = 70 } | Out-Null
        Shot 'phone-night'
        Stonehenge
        Shot 'phone-stonehenge'
        StonehengeOff
        NewYork
        Invoke-AppAction setView @{ az = 150; alt = 35; fov = 70 } | Out-Null
        Start-Sleep -Milliseconds 500
        Write-Host "phone draw ms/frame: $(DrawMs)"
    } finally {
        Invoke-Cdp 'Emulation.clearDeviceMetricsOverride' | Out-Null
    }
}
Write-Host "desktop draw ms/frame (current view): $(DrawMs)"
Invoke-AppAction live | Out-Null
