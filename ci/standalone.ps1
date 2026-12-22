$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$project = Join-Path $PSScriptRoot '..\VanaportalPatcher.csproj'
$output = Join-Path $PSScriptRoot '..\artifacts\standalone'
$release = Join-Path $PSScriptRoot '..\release-assets'
$buildNumber = if ($env:BUILD_NUMBER -match '^\d+$') { [int]$env:BUILD_NUMBER } else { 1 }
$version = "1.0.$buildNumber"
New-Item -ItemType Directory -Force -Path $output, $release | Out-Null

dotnet publish $project --configuration Release --runtime win-x64 --self-contained true `
  -p:WindowsPackageType=None `
  -p:WindowsAppSDKSelfContained=true `
  -p:PublishSingleFile=false `
  -p:Version=$version `
  --output $output
if ($LASTEXITCODE -ne 0) { throw "Standalone publish failed: $LASTEXITCODE" }

$wix = Join-Path $env:USERPROFILE '.dotnet\tools\wix.exe'
if (-not (Test-Path -LiteralPath $wix)) {
  dotnet tool install --global wix --version 5.0.2
  if ($LASTEXITCODE -ne 0) { throw "WiX installation failed: $LASTEXITCODE" }
}
if (-not (Test-Path -LiteralPath $wix)) { throw "WiX executable not found: $wix" }

$msi = Join-Path $release "VanaportalPatcher_${version}.0_windows_x64.msi"
& $wix build (Join-Path $PSScriptRoot '..\installer\VanaportalPatcher.wxs') `
  -d "ProductVersion=$version" `
  -d "PublishDir=$output" `
  -o $msi
if ($LASTEXITCODE -ne 0) { throw "WiX MSI build failed: $LASTEXITCODE" }
Write-Host "Standalone installer: $msi"
