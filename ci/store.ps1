$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$project = Join-Path $PSScriptRoot '..\VanaportalPatcher.csproj'
$manifestPath = Join-Path $PSScriptRoot '..\Package.appxmanifest'
$output = Join-Path $PSScriptRoot '..\artifacts\store'
$release = Join-Path $PSScriptRoot '..\release-assets'

[xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw
if ($manifest.Package.Identity.Name -ne 'Mandracord.VanaportalPatcher' -or
    $manifest.Package.Identity.Publisher -ne 'CN=6EE9E5F2-DB10-4624-BC9C-D0B51D127881' -or
    $manifest.Package.Properties.PublisherDisplayName -ne 'Mandracord') {
    throw 'Package manifest identity does not match the Store identity.'
}

$buildNumber = if ($env:BUILD_NUMBER -match '^\d+$') { [int]$env:BUILD_NUMBER } else { 1 }
$version = "1.0.$buildNumber.0"
New-Item -ItemType Directory -Force -Path $output, $release | Out-Null

dotnet publish $project --configuration Release --runtime win-x64 `
  --self-contained true `
  -p:WindowsPackageType=MSIX `
  -p:WindowsAppSDKSelfContained=true `
  -p:AppxPackage=true `
  -p:AppxPackageSigningEnabled=false `
  -p:UapAppxPackageBuildMode=StoreUpload `
  -p:AppxPackageUploadEnabled=true `
  -p:GenerateAppxPackageOnBuild=true `
  -p:AppxBundle=Never `
  -p:AppxPackageDir="$output\" `
  -p:PackageVersion=$version
if ($LASTEXITCODE -ne 0) { throw "MSIX publish failed: $LASTEXITCODE" }

$upload = Get-ChildItem -LiteralPath $output -Filter '*.msixupload' -File -Recurse | Select-Object -First 1
if (-not $upload) { throw "MSBuild produced no .msixupload package under $output" }
$destination = Join-Path $release "VanaportalPatcher_${version}_store.msixupload"
Copy-Item -LiteralPath $upload.FullName -Destination $destination -Force
Write-Host "Store upload package: $destination"
Write-Host 'Store ID: 9N44VFQ7LNF0'
Write-Host 'Package Family Name: Mandracord.VanaportalPatcher_x91m7esq5k3f4'
Write-Host 'Package SID: S-1-15-2-2369255383-139918575-2621677705-475684627-4031684688-2065691913-1507014539'
