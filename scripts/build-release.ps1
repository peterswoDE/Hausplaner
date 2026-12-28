<#
.SYNOPSIS
  Builds a Hausplaner release: Godot export, Inno Setup installer and latest.json for the auto-update
  (docs/07-release.md).

.EXAMPLE
  ./scripts/build-release.ps1 -Notes "Neu: Begehen, Materialien"            # build only
  ./scripts/build-release.ps1 -Notes "Neu: Begehen, Materialien" -Publish   # build + GitHub release v<Version>

.NOTES
  Needs: Godot .NET with the matching export templates (Editor → Export-Vorlagen verwalten), Inno Setup 6.
  The version comes from project.godot (application/config/version).
#>
param(
    # GitHub repository (owner/name) that hosts the releases; must be public, the app downloads without login.
    [string]$GitHubRepo = "peterswoDE/Hausplaner",
    # Other download location instead of GitHub (https); the installer's file name is appended.
    [string]$DownloadBaseUrl = "",
    # Create the GitHub release v<Version> with installer and latest.json (needs the GitHub CLI "gh", logged in).
    [switch]$Publish,
    [string]$Notes = "",
    # Godot .NET console executable; empty = "godot" from PATH, else the winget / Scoop install.
    [string]$Godot = "",
    [string]$Iscc = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$version = (Select-String -Path project.godot -Pattern '^config/version="(.+)"').Matches[0].Groups[1].Value
if (-not $version) { throw "Keine Version in project.godot (application/config/version)." }
Write-Host "Hausplaner $version"

if ($Publish) {
    # Windows PowerShell turns a native program's stderr into an error under "Stop"; gh reports via exit code.
    $ErrorActionPreference = "Continue"
    gh auth status 2>&1 | Out-Null
    $loggedIn = $LASTEXITCODE -eq 0
    gh release view "v$version" --repo $GitHubRepo 2>&1 | Out-Null
    $exists = $LASTEXITCODE -eq 0
    $ErrorActionPreference = "Stop"
    if (-not $loggedIn) { throw "GitHub-CLI nicht angemeldet (gh auth login)." }
    if ($exists) {
        throw "Release v$version gibt es schon. Erst die Version in project.godot (application/config/version) erhöhen."
    }
}

if (-not $Godot) {
    $cmd = Get-Command godot -ErrorAction SilentlyContinue
    if ($cmd) { $Godot = $cmd.Source }
    else {
        $roots = @("$env:LOCALAPPDATA\Microsoft\WinGet\Packages", "$env:USERPROFILE\scoop\apps", "$env:ProgramFiles\Godot")
        $Godot = $roots | Where-Object { Test-Path $_ } |
            ForEach-Object { Get-ChildItem $_ -Recurse -Filter "Godot_v*_mono_win64_console.exe" -ErrorAction SilentlyContinue } |
            Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $Godot) { throw "Godot .NET nicht gefunden; Pfad zur *_console.exe mit -Godot angeben." }
}
Write-Host "Godot: $Godot"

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
if (-not $DownloadBaseUrl) { $DownloadBaseUrl = "https://github.com/$GitHubRepo/releases/download/v$version" }
$url = $DownloadBaseUrl.TrimEnd('/') + "/" + (Split-Path -Leaf $setup)
$manifest = [ordered]@{ version = $version; url = $url; sha256 = $sha; notes = $Notes }
$latest = Join-Path $dist "latest.json"
# UTF-8 without BOM: the app's JSON parser must not see a byte order mark.
[System.IO.File]::WriteAllText($latest, ($manifest | ConvertTo-Json), (New-Object System.Text.UTF8Encoding $false))
Write-Host "latest.json geschrieben ($url)"

# 4. GitHub release (the app finds it via releases/latest/download/latest.json)
if ($Publish) {
    $title = "Hausplaner $version"
    $body = if ($Notes) { $Notes } else { $title }
    # Notes go through a file: Windows PowerShell splits native arguments at German quotes („ “).
    $notesFile = Join-Path ([System.IO.Path]::GetTempPath()) "hausplaner-notes-$version.md"
    [System.IO.File]::WriteAllText($notesFile, $body, (New-Object System.Text.UTF8Encoding $false))
    gh release create "v$version" $setup $latest --repo $GitHubRepo --title $title --notes-file $notesFile
    $code = $LASTEXITCODE
    Remove-Item $notesFile -ErrorAction SilentlyContinue
    if ($code -ne 0) { throw "GitHub-Release fehlgeschlagen." }
    Write-Host "Veröffentlicht: https://github.com/$GitHubRepo/releases/tag/v$version"
}
Write-Host "Fertig: $setup"
