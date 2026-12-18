# Fetch the IGRF-14 coefficient file into AstroTool.Core/Data so the build carries it (magnetic north for any date
# 1900-2030 in the Sightline panel). The file is public data from IAGA Working Group V-MOD, distributed by NOAA NCEI;
# see AstroTool.Core/Data/IGRF-SOURCE.md. Run once, check the summary it prints, then commit the file.

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$target = Join-Path $repoRoot "AstroTool.Core/Data/igrf14coeffs.txt"
$url = "https://www.ngdc.noaa.gov/IAGA/vmod/coeffs/igrf14coeffs.txt"

Write-Host "[igrf] Fetching $url"
$tmp = "$target.download"
Invoke-WebRequest -Uri $url -OutFile $tmp -UseBasicParsing

$lines = Get-Content $tmp
if (-not ($lines[0] -match "14th Generation International Geomagnetic Reference Field")) {
    Remove-Item $tmp
    throw "[igrf] The first line is not the IGRF-14 header; nothing was kept."
}
$rows = ($lines | Where-Object { $_ -match "^[gh]\s+\d+\s+\d+\s" }).Count
if ($rows -ne 195) {
    Remove-Item $tmp
    throw "[igrf] Expected 195 coefficient rows (degree 13), found $rows; nothing was kept."
}
Move-Item -Force $tmp $target
$hash = (Get-FileHash -Algorithm SHA256 $target).Hash
Write-Host "[igrf] Saved $target ($((Get-Item $target).Length) bytes, $rows coefficient rows, SHA-256 $hash)"
Write-Host "[igrf] Record the SHA-256 in AstroTool.Core/Data/IGRF-SOURCE.md, run the tests, and commit the file."
