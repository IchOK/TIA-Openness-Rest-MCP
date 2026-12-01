# Builds REST-API (V20 + V21 runtimes), TIA MCP and PlcSim MCP in Release and packs them into
# installer\output\PlcAutomation_Tools_Setup_<Version>.exe.
# Layout after installation: <InstallDir>\TiaREST\runtimes\v20|v21, <InstallDir>\TiaMCP, <InstallDir>\PlcSimMCP.
# Requires Inno Setup 6 (winget install JRSoftware.InnoSetup).
param(
  [string] $Version = "1.5.0",
  [string] $IsccPath
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$installerDir = Join-Path $root "installer"
$stage = Join-Path $installerDir "stage"

if (-not $IsccPath) {
  $IsccPath = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
  ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $IsccPath) {
  throw "Inno Setup (ISCC.exe) not found. Install it with 'winget install JRSoftware.InnoSetup' or pass -IsccPath."
}

if (Test-Path -LiteralPath $stage) {
  Remove-Item -LiteralPath $stage -Recurse -Force
}
$restStage = New-Item -ItemType Directory -Path (Join-Path $stage "TiaREST")
$mcpStage = Join-Path $stage "TiaMCP"

function Copy-RestRuntime {
  param([string] $OpennessTarget, [string] $Subdir, [string] $AppsettingsSource)
  Write-Host "== REST-API $OpennessTarget (Release)"
  dotnet msbuild "$root\PlcAutomation_Tool_TiaREST\PlcAutomation_Tool_TiaREST.csproj" `
    /p:Configuration=Release /p:OpennessTarget=$OpennessTarget /t:Rebuild /v:m -nologo
  if ($LASTEXITCODE -ne 0) { throw "REST $OpennessTarget build failed." }
  $out = Join-Path $root "PlcAutomation_Tool_TiaREST\bin\Release\$Subdir"
  $dest = New-Item -ItemType Directory -Path (Join-Path $restStage "runtimes\$Subdir")
  Get-ChildItem $out -File |
    Where-Object { $_.Extension -in ".exe", ".dll", ".config", ".json" -or $_.Name -eq "PlcAutomation_Tool_TiaREST.xml" } |
    Copy-Item -Destination $dest
  $wwwrootSrc = Join-Path $out "wwwroot"
  if (-not (Test-Path -LiteralPath $wwwrootSrc)) {
    throw "wwwroot missing in $OpennessTarget Release output."
  }
  Copy-Item -LiteralPath $wwwrootSrc -Destination (Join-Path $dest "wwwroot") -Recurse -Force
  Copy-Item -LiteralPath $AppsettingsSource -Destination (Join-Path $dest "appsettings.json") -Force
}

$restProj = Join-Path $root "PlcAutomation_Tool_TiaREST"
Copy-RestRuntime -OpennessTarget "V20" -Subdir "v20" -AppsettingsSource (Join-Path $restProj "appsettings.v20.json")
Copy-RestRuntime -OpennessTarget "V21" -Subdir "v21" -AppsettingsSource (Join-Path $restProj "appsettings.json")

Write-Host "== MCP-Server (Release, self-contained win-x64)"
dotnet publish "$root\PlcAutomation_Tool_TiaMCP\PlcAutomation_Tool_TiaMCP.csproj" -c Release -r win-x64 --self-contained true -o $mcpStage -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "MCP publish failed." }
Get-ChildItem $mcpStage -Filter *.pdb -Recurse | Remove-Item

$plcSimStage = Join-Path $stage "PlcSimMCP"
Write-Host "== PlcSim-MCP (Release, self-contained win-x64)"
dotnet publish "$root\PlcAutomation_Tool_PlcSimMCP\PlcAutomation_Tool_PlcSimMCP.csproj" -c Release -r win-x64 --self-contained true -o $plcSimStage -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw "PlcSim MCP publish failed." }
Get-ChildItem $plcSimStage -Filter *.pdb -Recurse | Remove-Item

$mcpDefaults = (Get-Content -LiteralPath (Join-Path $mcpStage "appsettings.json") -Raw | ConvertFrom-Json).TiaMcp
$plcSimDefaults = (Get-Content -LiteralPath (Join-Path $plcSimStage "appsettings.json") -Raw | ConvertFrom-Json).PlcSimMcp
$defaultSiemens = "C:\Program Files\Siemens\Automation"

Write-Host "== Installer"
& $IsccPath "/DAppVersion=$Version" "/DStageDir=$stage" `
  "/DDefaultMcpPort=$($mcpDefaults.Port)" `
  "/DDefaultPlcSimMcpPort=$($plcSimDefaults.Port)" `
  "/DDefaultRestPortV20=6281" "/DDefaultRestPortV21=6282" `
  "/DDefaultSiemensPath=$defaultSiemens" `
  "$installerDir\PlcAutomation_Tools.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed." }

Write-Host "Installer: $installerDir\output\PlcAutomation_Tools_Setup_$Version.exe"
