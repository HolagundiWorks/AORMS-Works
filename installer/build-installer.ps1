#Requires -Version 5.1
<#
.SYNOPSIS
  Publish AORMS-Works (self-contained win-x64, unpackaged) with both engines and build AORMS-Works-Setup-<version>.exe with Inno Setup 6.
  Everything comes from the AORMS-Works folder: app\ (the .NET app and the native operations engine) and engine\ (the drawing engine, aorms_cad_host.dll).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File AORMS-Works\installer\build-installer.ps1

.EXAMPLE
  powershell -File build-installer.ps1 -AppVersion 1.0.1 -SkipEngineBuild -SkipHostBuild
#>
[CmdletBinding()]
param(
    [string] $AppVersion = "",
    [switch] $SkipEngineBuild,
    [switch] $SkipHostBuild,
    [switch] $SkipPublish
)

$ErrorActionPreference = "Stop"

$InstallerDir = $PSScriptRoot
$Root = Split-Path $InstallerDir -Parent
$DesktopDir = Join-Path $Root "app"
$EngineRoot = Join-Path $Root "engine"
$AppProj = Join-Path $DesktopDir "AormsWorks\AormsWorks.csproj"
$EngineDll = Join-Path $DesktopDir "build\bbs_engine.dll"
$HostDll = Join-Path $EngineRoot "target\release\aorms_cad_host.dll"
$PublishDir = Join-Path $Root "artifacts\publish"
$InstallerOutDir = Join-Path $Root "artifacts\installer"
$IssPath = Join-Path $InstallerDir "AORMS-Works.iss"
$LicensePath = Join-Path $Root "LICENSE"

function Get-AppVersionFromCsproj {
    param([string] $Csproj)
    [xml] $xml = Get-Content -LiteralPath $Csproj -Raw
    $ver = $xml.SelectSingleNode("//Version")
    if ($ver -and $ver.InnerText.Trim()) { return $ver.InnerText.Trim() }
    return "1.0.0"
}

function Find-ISCC {
    $candidates = [System.Collections.Generic.List[string]]::new()
    $fromPath = Get-Command ISCC -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
    if ($fromPath) { [void]$candidates.Add($fromPath) }
    foreach ($p in @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
            "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
        )) {
        if ($p -and (Test-Path -LiteralPath $p)) { [void]$candidates.Add($p) }
    }
    if ($candidates.Count -gt 0) { return $candidates[0] }
    return $null
}

if (-not $AppVersion) {
    $AppVersion = Get-AppVersionFromCsproj -Csproj $AppProj
}

Write-Host "=== AORMS-Works Setup.exe installer ===" -ForegroundColor Cyan
Write-Host "Version : $AppVersion"
Write-Host "Publish : $PublishDir"
Write-Host ""

if (-not (Test-Path -LiteralPath $LicensePath)) {
    throw "LICENSE file missing at $LicensePath"
}

$iscc = Find-ISCC
if (-not $iscc) {
    throw "Inno Setup 6 not found (ISCC.exe). Install it from https://jrsoftware.org/isdl.php and rerun this script."
}

# --- Engine DLL ---
if (-not (Test-Path -LiteralPath $EngineDll)) {
    if ($SkipEngineBuild) {
        throw "bbs_engine.dll not found at '$EngineDll'. Build the engine or omit -SkipEngineBuild."
    }
    $cmake = $null
    foreach ($c in @(
            "cmake",
            "${env:ProgramFiles}\CMake\bin\cmake.exe",
            "${env:ProgramFiles(x86)}\CMake\bin\cmake.exe",
            "${env:LOCALAPPDATA}\Programs\CMake\bin\cmake.exe"
        )) {
        if ($c -eq "cmake") {
            $cmd = Get-Command cmake -ErrorAction SilentlyContinue
            if ($cmd) { $cmake = $cmd.Source; break }
        } elseif (Test-Path -LiteralPath $c) { $cmake = $c; break }
    }
    if (-not $cmake) { throw "cmake not found and bbs_engine.dll missing." }
    Write-Host "Building bbs_engine.dll..." -ForegroundColor Yellow
    $buildDir = Join-Path $DesktopDir "build"
    if (-not (Test-Path -LiteralPath (Join-Path $buildDir "CMakeCache.txt"))) {
        & $cmake -S $DesktopDir -B $buildDir -G Ninja
        if ($LASTEXITCODE -ne 0) { throw "cmake configure failed ($LASTEXITCODE)" }
    }
    & $cmake --build $buildDir --config Release --target bbs_engine
    if ($LASTEXITCODE -ne 0) { throw "cmake build bbs_engine failed ($LASTEXITCODE)" }
} else {
    Write-Host "Engine  : $EngineDll (ok)"
}

# --- Drawing engine (aorms_cad_host.dll) from AORMS-Works\engine ---
if (-not $SkipHostBuild) {
    $cargo = Get-Command cargo -ErrorAction SilentlyContinue
    if (-not $cargo) { throw "cargo not found: install Rust (rustup) or pass -SkipHostBuild with $HostDll already built." }
    Write-Host "Building aorms_cad_host.dll..." -ForegroundColor Yellow
    Push-Location $EngineRoot
    try {
        & cargo build --release -p aorms-cad-host
        if ($LASTEXITCODE -ne 0) { throw "cargo build -p aorms-cad-host failed ($LASTEXITCODE)" }
    } finally { Pop-Location }
}
if (-not (Test-Path -LiteralPath $HostDll)) { throw "aorms_cad_host.dll not found at '$HostDll'." }
Write-Host "Host    : $HostDll (ok)"

# --- Publish unpackaged (override MSIX for classic installer payload) ---
if (-not $SkipPublish) {
    Write-Host "Publishing self-contained win-x64 (unpackaged)..." -ForegroundColor Yellow
    if (Test-Path -LiteralPath $PublishDir) {
        Remove-Item -LiteralPath $PublishDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $PublishDir -Force | Out-Null

    & dotnet publish $AppProj `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:Platform=x64 `
        -p:WindowsPackageType=None `
        -p:PublishSingleFile=false `
        -p:GenerateAppxPackageOnBuild=false `
        -p:AppxPackageSigningEnabled=false `
        "-p:AormsWorksCadHost=$HostDll" `
        -o $PublishDir

    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
}

$exe = Join-Path $PublishDir "AORMS-Works.exe"
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Publish output missing AORMS-Works.exe at $PublishDir"
}
if (-not (Test-Path -LiteralPath (Join-Path $PublishDir "aorms_cad_host.dll"))) {
    throw "Publish output missing aorms_cad_host.dll at $PublishDir"
}

$pubEngine = Join-Path $PublishDir "bbs_engine.dll"
if (-not (Test-Path -LiteralPath $pubEngine)) {
    Write-Host "Copying bbs_engine.dll into publish folder..." -ForegroundColor Yellow
    Copy-Item -LiteralPath $EngineDll -Destination $pubEngine -Force
}

Write-Host "Publish : AORMS-Works.exe + bbs_engine.dll + aorms_cad_host.dll ready"

Write-Host "Compiling installer with $iscc ..." -ForegroundColor Yellow
New-Item -ItemType Directory -Path $InstallerOutDir -Force | Out-Null

$isccArgs = @("/DAppVersion=$AppVersion")
& $iscc @isccArgs $IssPath
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

$setupName = "AORMS-Works-Setup-$AppVersion.exe"
$setup = Join-Path $InstallerOutDir $setupName
if (-not (Test-Path -LiteralPath $setup)) {
    throw "Expected installer not found: $setup"
}

# Optional Authenticode — no secrets means unsigned (exit 0). See docs/PACKAGING.md.
$signScript = Join-Path $InstallerDir "sign.ps1"
if (Test-Path -LiteralPath $signScript) {
    Write-Host "Signing (if material present)..." -ForegroundColor Yellow
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $signScript $setup
    if ($LASTEXITCODE -ne 0) { throw "sign.ps1 failed ($LASTEXITCODE)" }
}

Write-Host ""
Write-Host "Installer ready:" -ForegroundColor Green
Write-Host "  $setup"
Write-Host "  Installs to %LocalAppData%\Programs\AORMS-Works\"
Write-Host ""
Get-Item $setup | Format-List FullName, Length, LastWriteTime
