<#
.SYNOPSIS
  Build (optional) and launch the Windows AstroTool build for automated QA, with the WebView2 DevTools
  port open so scripts/qa/cdp.ps1 can drive it.

.DESCRIPTION
  By default the app runs on a separate, never-shown desktop (StudioKit start-offscreen.ps1) so it can't
  steal focus while the owner is at the PC. -Visible runs it normally.
  Stops the instance this script started last time (pid in artifacts/qa/app.pid); never touches others.
  Writes the app log to %TEMP%\AstroTool.log (cleared on start).
  The Windows build keeps its settings and saved data (field log, sites, horizons) in the owner's own folder
  (%LOCALAPPDATA%\User Name\com.squidpony.astrotool), which QA runs change. Before each launch this script copies its
  Settings and Data folders to artifacts\qa\data-snapshots\<time> (the last 10 are kept); restore one with
  scripts/qa/restore-app-data.ps1 (2026-12-18, after QA runs were found writing into the owner's real field log).

.EXAMPLE
  pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build
  . scripts/qa/cdp.ps1; Connect-Cdp; Invoke-CdpEval 'location.pathname'
#>
param(
    [switch]$Build,
    [switch]$Visible,
    [int]$Port = 9333,
    [string]$Configuration = 'Debug',
    [string]$OffscreenScript = 'C:\code\StudioKit\scripts\autonomy\start-offscreen.ps1'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$tfm = 'net10.0-windows10.0.19041.0'
$exe = Join-Path $repo "AstroTool\bin\$Configuration\$tfm\win-x64\AstroTool.exe"
$stateDir = Join-Path $repo 'artifacts\qa'
$pidFile = Join-Path $stateDir 'app.pid'
New-Item -ItemType Directory -Force $stateDir | Out-Null

if (Test-Path $pidFile) {
    $old = Get-Content $pidFile -ErrorAction SilentlyContinue
    if ($old) {
        $p = Get-Process -Id $old -ErrorAction SilentlyContinue
        if ($p -and $p.ProcessName -eq 'AstroTool') { Stop-Process -Id $old -Force; Start-Sleep -Milliseconds 500 }
    }
    Remove-Item $pidFile -ErrorAction SilentlyContinue
}

if ($Build) {
    & dotnet build (Join-Path $repo 'AstroTool\AstroTool.csproj') -f $tfm -r win-x64 -c $Configuration -v q -nologo
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
}
if (-not (Test-Path $exe)) { throw "No build at $exe (use -Build)" }

# Snapshot the owner's app data before QA changes it (see the description).
$appData = Join-Path $env:LOCALAPPDATA 'User Name\com.squidpony.astrotool'
$snapRoot = Join-Path $stateDir 'data-snapshots'
if (Test-Path $appData) {
    $snap = Join-Path $snapRoot (Get-Date -Format 'yyyyMMdd-HHmmss')
    New-Item -ItemType Directory -Force $snap | Out-Null
    foreach ($d in 'Settings', 'Data') {
        $src = Join-Path $appData $d
        if (Test-Path $src) { Copy-Item $src (Join-Path $snap $d) -Recurse -Force }
    }
    Get-ChildItem $snapRoot -Directory | Sort-Object Name -Descending | Select-Object -Skip 10 | Remove-Item -Recurse -Force
    Write-Host "App data snapshot: $snap"
}

Remove-Item (Join-Path $env:TEMP 'AstroTool.log') -ErrorAction SilentlyContinue
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$Port"
# One WebView2 profile per checkout: instances sharing a profile share one browser process, so a second
# worktree's app would ignore its own -Port. Lets parallel worktrees each run a QA instance.
$env:WEBVIEW2_USER_DATA_FOLDER = Join-Path $stateDir 'webview2'

function Start-AppOnce {
    if ($Visible) { return (Start-Process $exe -WorkingDirectory (Split-Path $exe) -PassThru).Id }
    if (-not (Test-Path $OffscreenScript)) { throw "Offscreen launcher not found: $OffscreenScript (use -Visible)" }
    return & $OffscreenScript -FilePath $exe -WorkingDirectory (Split-Path $exe) -NoWait
}

# A launch straight after a build sometimes exits before logging anything (seen 2026-12-03); retry once.
$log = Join-Path $env:TEMP 'AstroTool.log'
# Retry only when the process has exited: a slow start on a busy machine is still running, and relaunching it
# left an orphan that locked the next build. The log is shared by parallel instances, so it's no start signal.
for ($attempt = 1; $attempt -le 2; $attempt++) {
    $appPid = Start-AppOnce
    $appPid | Set-Content $pidFile
    $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline -and -not (Test-Path $log) -and (Get-Process -Id $appPid -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 500 }
    if (Get-Process -Id $appPid -ErrorAction SilentlyContinue) { break }
    Write-Host "Launch attempt $attempt exited early; retrying"
    Start-Sleep -Seconds 2
}
"AstroTool pid $appPid, DevTools port $Port"
