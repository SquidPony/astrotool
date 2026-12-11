<#
.SYNOPSIS
  Screenshot every page and sky panel at phone (390x844) and desktop size, for judging layout and legibility as
  before/after pairs. Saves <Out>/<Tag>-<phone|desktop>-<scene>.png. Also prints every visible button, input or
  select smaller than 40 px on its short side (tap-target check) per scene.
.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build -Port 9351
  pwsh -NoProfile -File scripts/qa/look-pages.ps1 -Port 9351 -Tag after
  pwsh -NoProfile -File scripts/qa/look-pages.ps1 -Port 9351 -Tag after -Size phone -Only tools,settings -Night
#>
param(
    [int]$Port = 9333,
    [string]$Tag = 'after',
    [ValidateSet('both', 'phone', 'desktop')][string]$Size = 'both',
    [string[]]$Only = @(),
    [switch]$Night,           # also shoot each scene in night-vision (red) mode
    [string]$Out = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'artifacts\qa\polish')
)
$ErrorActionPreference = 'Stop'
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
. (Join-Path $PSScriptRoot 'cdp.ps1')
New-Item -ItemType Directory -Force $Out | Out-Null
Connect-Cdp -Port $Port | Out-Null
Wait-AppReady

function Want($name) { $Only.Count -eq 0 -or $Only -contains $name }
# Controls under 40 px on their short side (checkboxes and radios count with their label).
$smallJs = @'
(() => { const out = [];
  for (const el of document.querySelectorAll('.astro-app button, .astro-app a, .astro-app select, .astro-app input, .astro-app summary')) {
    let r = el.getBoundingClientRect();
    if ((el.type === 'checkbox' || el.type === 'radio') && el.closest('label')) r = el.closest('label').getBoundingClientRect();
    if (!r.width || r.bottom < 0 || r.top > innerHeight) continue;
    if (Math.min(r.width, r.height) < 39.5) out.push((el.className || el.tagName).toString().split(' ')[0] + ' ' + Math.round(r.width) + 'x' + Math.round(r.height));
  }
  return [...new Set(out)].join(', '); })()
'@
function Shot($size, $name) {
    Start-Sleep -Milliseconds 900
    Save-CdpShot (Join-Path $Out "$Tag-$size-$name.png") | Out-Null
    $small = Invoke-CdpEval $smallJs
    Write-Host "shot $Tag-$size-$name$(if ($small) { "   <40px: $small" })"
    if ($Night) {
        Invoke-CdpEval "document.querySelector('.astro-app').classList.add('night')" | Out-Null
        Start-Sleep -Milliseconds 300
        Save-CdpShot (Join-Path $Out "$Tag-$size-$name-night.png") | Out-Null
        Invoke-CdpEval "document.querySelector('.astro-app').classList.remove('night')" | Out-Null
    }
}
function Go($page) {
    Invoke-AppAction goto @{ page = $page } | Out-Null
    Start-Sleep -Milliseconds 300
    Scroll 0   # the scroll position otherwise carries over from the previous page
}
function Scroll($y) { Invoke-CdpEval "document.querySelector('.astro-main').scrollTop = $y" | Out-Null }
# A made-up skyline used only to exercise the measured-horizon drawing in QA shots (not survey data).
$testSkyline = "0,0.4`n20,0.9`n35,1.6`n44,0.9`n50,0.6`n58,1.1`n70,2.4`n85,1.2`n110,0.5`n180,0.2`n250,1.0`n300,2.0`n340,0.7"

function Scenes($size) {
    Invoke-AppAction setRate @{ rate = 0 } | Out-Null
    Invoke-AppAction setLocation @{ lat = 40.7128; lon = -74.006; height = 10; name = 'New York, NY'; tz = 'America/New_York' } | Out-Null
    Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null

    if (Want 'sky') {
        Go '/'
        Invoke-AppAction panel @{ name = 'none' } | Out-Null
        Invoke-AppAction clearSelection | Out-Null
        Invoke-AppAction layer @{ name = 'archaeo'; value = $false } | Out-Null
        Invoke-AppAction setView @{ az = 150; alt = 35; fov = 70 } | Out-Null
        Shot $size 'sky'
        Invoke-AppAction setView @{ az = 90; alt = 40; fov = 100 } | Out-Null   # labels up against the header and buttons
        Shot $size 'sky-east'
        Invoke-AppAction setLocation @{ lat = 51.1789; lon = -1.8262; height = 100; name = 'Stonehenge, England'; tz = 'Europe/London' } | Out-Null
        Invoke-AppAction setTime @{ utc = '-2499-07-01T03:53:00Z (Julian)' } | Out-Null
        Invoke-AppAction setHorizon @{ text = $testSkyline } | Out-Null
        Invoke-AppAction layer @{ name = 'archaeo'; value = $true } | Out-Null
        Invoke-AppAction setView @{ az = 52; alt = 6; fov = 42 } | Out-Null
        Shot $size 'sky-alignments'
        Invoke-AppAction setView @{ az = 90; alt = 10; fov = 110 } | Out-Null
        Shot $size 'sky-alignments-wide'
        Invoke-AppAction layer @{ name = 'archaeo'; value = $false } | Out-Null
        Invoke-AppAction setHorizon @{ text = '' } | Out-Null
        Invoke-AppAction setLocation @{ lat = 40.7128; lon = -74.006; height = 10; name = 'New York, NY'; tz = 'America/New_York' } | Out-Null
        Invoke-AppAction setTime @{ utc = '2026-12-04T03:00:00Z' } | Out-Null
        Invoke-AppAction setView @{ az = 150; alt = 35; fov = 70 } | Out-Null
    }
    if (Want 'panels') {
        Go '/'
        foreach ($p in 'search', 'layers', 'time', 'sightline') {
            Invoke-AppAction panel @{ name = $p } | Out-Null
            Shot $size "sky-$p"
        }
        Invoke-AppAction panel @{ name = 'none' } | Out-Null
        Invoke-AppAction select @{ id = 'jupiter'; center = $true; fov = 40 } | Out-Null
        Shot $size 'sky-object'
        Invoke-AppAction clearSelection | Out-Null
    }
    if (Want 'system') {
        Go '/solar-system'
        Shot $size 'system'
    }
    if (Want 'tools') {
        Go '/tools'
        Shot $size 'tools'
        Invoke-AppAction toolsLunar @{ back = 2; ahead = 18 } | Out-Null
        Shot $size 'tools-lunar'
        Invoke-AppAction toolsHeliacal @{ id = 'hip:32349' } | Out-Null
        Invoke-CdpEval "document.querySelectorAll('.astro-main .card')[1].scrollIntoView()" | Out-Null
        Shot $size 'tools-heliacal'
        Invoke-CdpEval "document.querySelectorAll('.astro-main .card')[2].scrollIntoView()" | Out-Null
        Shot $size 'tools-log'
    }
    if (Want 'events') {
        Go '/alerts'
        Shot $size 'events'
        Invoke-CdpEval "document.querySelector('.alerts-card').open = true" | Out-Null
        Shot $size 'events-alerts'
        Invoke-CdpEval "document.querySelector('.alerts-card').open = false" | Out-Null
    }
    if (Want 'settings') {
        Go '/settings'
        Shot $size 'settings'
        $h = [int](Invoke-CdpEval "document.querySelector('.astro-main').scrollHeight")
        $step = [int](Invoke-CdpEval "document.querySelector('.astro-main').clientHeight") - 60
        for ($i = 1; $i * $step -lt $h - 60 -and $i -le 5; $i++) { Scroll ($i * $step); Shot $size "settings-$($i + 1)" }
        Scroll 0
    }
    if (Want 'tours') {
        Go '/tours'
        Shot $size 'tours'
    }
}

try {
    if ($Size -ne 'desktop') {
        Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = 390; height = 844; deviceScaleFactor = 2; mobile = $true } | Out-Null
        try { Start-Sleep -Milliseconds 600; Scenes 'phone' }
        finally { Invoke-Cdp 'Emulation.clearDeviceMetricsOverride' | Out-Null }
    }
    if ($Size -ne 'phone') { Start-Sleep -Milliseconds 600; Scenes 'desktop' }
}
finally {
    try { Go '/'; Invoke-AppAction live | Out-Null } catch { }
    Disconnect-Cdp
}
"Shots in $Out"
