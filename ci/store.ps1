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

$manifest.Package.Identity.SetAttribute('Version', $version)
$manifest.Save([IO.Path]::GetFullPath($manifestPath))

dotnet publish $project --configuration Release --runtime win-x64 `
  --self-contained true `
  -p:WindowsPackageType=MSIX `
  -p:WindowsAppSDKSelfContained=true `
  -p:AppxPackage=true `
  -p:AppxPackageSigningEnabled=false `
  -p:UapAppxPackageBuildMode=SideloadOnly `
  -p:AppxPackageUploadEnabled=false `
  -p:GenerateAppxPackageOnBuild=true `
  -p:AppxBundle=Never `
  -p:AppxPackageDir="$output\" `
  -p:PackageVersion=$version
if ($LASTEXITCODE -ne 0) { throw "MSIX publish failed: $LASTEXITCODE" }

$packages = @(Get-ChildItem -LiteralPath $output -Filter '*_x64.msix' -File -Recurse)
if ($packages.Count -ne 1) { throw "Expected one x64 MSIX, found $($packages.Count)" }
$package = $packages[0]
$msix = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
    $metadata = [xml]::new()
    $metadata.Load($msix.GetEntry('AppxManifest.xml').Open())
    if ($metadata.Package.Identity.Version -ne $version) { throw "Expected embedded version $version" }
} finally { $msix.Dispose() }

$destination = Join-Path $release "VanaportalPatcher_${version}_store.msixupload"
$zip = [IO.Compression.ZipFile]::Open($destination, [IO.Compression.ZipArchiveMode]::Create)
try {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $package.FullName, $package.Name) | Out-Null
} finally { $zip.Dispose() }
Write-Host "Store upload package: $destination"
Write-Host 'Store ID: 9N44VFQ7LNF0'
Write-Host 'Package Family Name: Mandracord.VanaportalPatcher_x91m7esq5k3f4'
Write-Host 'Package SID: S-1-15-2-2369255383-139918575-2621677705-475684627-4031684688-2065691913-1507014539'
