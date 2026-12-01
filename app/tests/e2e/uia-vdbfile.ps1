# Deprecated: use uia-project-takeoff.ps1 with a .acly project file.
param(
  [string]$Exe,
  [string]$Vdb,
  [string]$Project
)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = if ($Project) { $Project } elseif ($Vdb) { $Vdb -replace '\.vdb$','.acly' } else { "" }
if (-not $projectPath -or -not (Test-Path -LiteralPath $projectPath)) {
  Write-Error "Pass -Project path to a .acly file (legacy -Vdb is not supported). Example: uia-project-takeoff.ps1 -Exe ... -Project ...\small.acly"
  exit 2
}
& (Join-Path $here "uia-project-takeoff.ps1") -Exe $Exe -Project $projectPath
