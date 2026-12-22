<#
.SYNOPSIS
  Put back the Windows app's settings and saved data from a snapshot taken by start-app.ps1.

.DESCRIPTION
  Lists the snapshots in artifacts\qa\data-snapshots when run without -Snapshot. With -Snapshot <name> (or 'latest'),
  copies its Settings and Data folders back over %LOCALAPPDATA%\User Name\com.squidpony.astrotool, after saving the
  current ones as a new snapshot named <time>-before-restore. Refuses while AstroTool is running.

.EXAMPLE
  pwsh -NoProfile -File scripts/qa/restore-app-data.ps1
  pwsh -NoProfile -File scripts/qa/restore-app-data.ps1 -Snapshot latest
#>
param([string]$Snapshot)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$snapRoot = Join-Path $repo 'artifacts\qa\data-snapshots'
$appData = Join-Path $env:LOCALAPPDATA 'User Name\com.squidpony.astrotool'

$snaps = @(Get-ChildItem $snapRoot -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending)
if (-not $Snapshot) {
    if ($snaps.Count -eq 0) { "No snapshots in $snapRoot"; return }
    $snaps | ForEach-Object { $_.Name }
    return
}
if (Get-Process -Name AstroTool -ErrorAction SilentlyContinue) { throw 'AstroTool is running: close it first.' }
$pick = if ($Snapshot -eq 'latest') { $snaps | Where-Object { $_.Name -notlike '*-before-restore' } | Select-Object -First 1 } else { $snaps | Where-Object Name -eq $Snapshot }
if (-not $pick) { throw "No snapshot '$Snapshot' in $snapRoot" }

$keep = Join-Path $snapRoot ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-before-restore')
New-Item -ItemType Directory -Force $keep | Out-Null
foreach ($d in 'Settings', 'Data') {
    $cur = Join-Path $appData $d
    if (Test-Path $cur) { Copy-Item $cur (Join-Path $keep $d) -Recurse -Force }
    $src = Join-Path $pick.FullName $d
    if (Test-Path $src) {
        # Exact restore: the current folder was saved above, so clear it (files made after the snapshot go too).
        if (Test-Path $cur) { Remove-Item $cur -Recurse -Force }
        New-Item -ItemType Directory -Force $cur | Out-Null
        Copy-Item (Join-Path $src '*') $cur -Recurse -Force
    }
}
"Restored $($pick.Name) (the data before it is in $keep)"
