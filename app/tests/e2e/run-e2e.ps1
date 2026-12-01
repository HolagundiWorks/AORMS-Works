# Build AORMS-Works to $OutDir (if needed) and run UIA e2e scripts.
param(
  [string]$OutDir = "$env:TEMP\aorms-works",
  [string]$Project = (Resolve-Path "$PSScriptRoot\..\..\Office.Shared.Tests\Fixtures\small.acly").Path,
  [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\..\.."
$proj = Join-Path $root "AormsWorks\AormsWorks.csproj"
$exe = Join-Path $OutDir "AORMS-Works.exe"

if (-not $SkipBuild) {
  Push-Location $root
  try {
    dotnet build $proj -c Debug -p:Platform=x64 -p:WindowsPackageType=None -o $OutDir | Out-Host
    if (Test-Path (Join-Path $root "build\bbs_engine.dll")) {
      Copy-Item -Force (Join-Path $root "build\bbs_engine.dll") $OutDir
    }
  } finally { Pop-Location }
}

if (-not (Test-Path -LiteralPath $exe)) { throw "Missing $exe" }

& "$PSScriptRoot\uia-smoke.ps1" -Exe $exe
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& "$PSScriptRoot\uia-project-takeoff.ps1" -Exe $exe -Project $Project
exit $LASTEXITCODE
