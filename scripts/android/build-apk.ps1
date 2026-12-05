<#
.SYNOPSIS
  Build a signed release APK (arm64) and optionally install it on the shared phone over adb.

.DESCRIPTION
  Toolchain quirks on this machine (2026-12-03):
  - The Android/MAUI workloads are installed for SDK band 10.0.100 only, while the default `dotnet` resolves
    10.0.301 (global.json rolls forward). So we run the 10.0.100 SDK explicitly.
  - Xamarin.Android needs JDK 21; the machine default is JDK 25. Android Studio's bundled JBR is 21.
  - Only Android platform 36.1 is installed (installing 36 would need the SDK licence accepted by the owner), so
    the project targets net10.0-android36.1.
  Install follows C:\code\StudioKit\working-with-eben\tools\android-and-adb.md: address the phone by serial,
  tell other sessions before launching or screen capture. This script installs only; pass -Launch to start it.

.EXAMPLE
  pwsh -NoProfile -File scripts/android/build-apk.ps1 -Install -Device 192.168.0.111:39665
#>
param(
    [switch]$Install,
    [switch]$Launch,
    [string]$Device = '',
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$sdk = 'C:\Program Files\dotnet\sdk\10.0.100\dotnet.dll'
$jdk = 'C:\Program Files\Android\Android Studio\jbr'
$out = Join-Path $repo 'artifacts\android'
$adb = Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
$package = 'com.squidpony.astrotool'
# Sign with the machine's standard Android debug key (well-known passwords, not a secret) so every build can
# update the installed app. A store/release key would be the owner's to create.
$keystore = Join-Path $env:USERPROFILE '.android\debug.keystore'
$signing = @('-p:AndroidKeyStore=true', "-p:AndroidSigningKeyStore=$keystore", '-p:AndroidSigningKeyAlias=androiddebugkey',
    '-p:AndroidSigningKeyPass=android', '-p:AndroidSigningStorePass=android')

& dotnet exec $sdk publish (Join-Path $repo 'AstroTool\AstroTool.csproj') -f net10.0-android36.1 -c $Configuration `
    -p:EnableAndroidTarget=true -p:AndroidPackageFormat=apk -p:RuntimeIdentifier=android-arm64 "-p:JavaSdkDirectory=$jdk" @signing -o $out -v q
if ($LASTEXITCODE -ne 0) { throw "APK build failed" }
$apk = Join-Path $out "$package-Signed.apk"
Write-Host "APK: $apk ($([math]::Round((Get-Item $apk).Length / 1MB, 1)) MB)"

if ($Install -or $Launch) {
    if (-not $Device) {
        # Wi-Fi debugging port changes; find it over mDNS (phone must be awake with Wireless debugging on).
        $svc = & $adb mdns services | Select-String '_adb-tls-connect' | Select-Object -First 1
        if (-not $svc) { throw "Phone not found over mDNS; pass -Device <ip:port> or connect USB" }
        $Device = ($svc.ToString() -split '\s+')[-1]
        & $adb connect $Device | Out-Host
    }
    & $adb -s $Device install -r $apk | Out-Host
    if ($Launch) { & $adb -s $Device shell monkey -p $package -c android.intent.category.LAUNCHER 1 | Out-Host }
}
