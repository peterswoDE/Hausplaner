<#
.SYNOPSIS
  Builds a Hausplaner release: Godot export, Inno Setup installer and latest.json for the auto-update
  (docs/07-release.md).

.EXAMPLE
  ./scripts/build-release.ps1 -DownloadBaseUrl "https://example.org/hausplaner/" -Notes "Neu: Begehen, Materialien"

.NOTES
  Needs: Godot .NET with the matching export templates (Editor → Export-Vorlagen verwalten), Inno Setup 6.
  The version comes from project.godot (application/config/version).
#>
param(
    # Where the installer will be downloadable; the installer's file name is appended. Must be https.
    [string]$DownloadBaseUrl = "",
    [string]$Notes = "",
    [string]$Godot = "godot",
    [string]$Iscc = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$version = (Select-String -Path project.godot -Pattern '^config/version="(.+)"').Matches[0].Groups[1].Value
if (-not $version) { throw "Keine Version in project.godot (application/config/version)." }
Write-Host "Hausplaner $version"

if (-not $Iscc) {
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe")
    $Iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $Iscc) { throw "Inno Setup 6 (ISCC.exe) nicht gefunden; Pfad mit -Iscc angeben." }
}

# 1. Tests and Godot export
dotnet test tests/Hausplaner.Core.Tests
if ($LASTEXITCODE -ne 0) { throw "Tests fehlgeschlagen." }
$build = Join-Path $root "build\windows"
if (Test-Path $build) { Remove-Item -Recurse -Force $build }
New-Item -ItemType Directory -Force $build | Out-Null
& $Godot --headless --path . --export-release "Windows Desktop" "build/windows/Hausplaner.exe"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$build\Hausplaner.exe")) {
    throw "Godot-Export fehlgeschlagen (Export-Vorlagen für diese Godot-Version installiert?)."
}

# 2. Installer
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
& $Iscc "/DAppVersion=$version" "/DSourceDir=$build" "/DOutputDir=$dist" "installer\Hausplaner.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup fehlgeschlagen." }
$setup = Join-Path $dist "Hausplaner-Setup-$version.exe"

# 3. Update manifest
$sha = (Get-FileHash -Algorithm SHA256 $setup).Hash.ToLowerInvariant()
if ($DownloadBaseUrl) {
    $url = $DownloadBaseUrl.TrimEnd('/') + "/" + (Split-Path -Leaf $setup)
    $manifest = [ordered]@{ version = $version; url = $url; sha256 = $sha; notes = $Notes }
    $manifest | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $dist "latest.json")
    Write-Host "latest.json geschrieben ($url)"
} else {
    Write-Host "Ohne -DownloadBaseUrl kein latest.json (SHA-256: $sha)."
}
Write-Host "Fertig: $setup"
