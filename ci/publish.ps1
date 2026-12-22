$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

if ([string]::IsNullOrWhiteSpace($env:GH_TOKEN)) { throw 'Missing GitHub release token.' }
if ([string]::IsNullOrWhiteSpace($env:RELEASE_SHA)) { throw 'Missing checked-out release SHA.' }
$version = if ($env:BUILD_NUMBER -match '^\d+$') { "1.0.$([int]$env:BUILD_NUMBER).0" } else { '1.0.1.0' }
$tag = "v$version"
$assets = @(Get-ChildItem -LiteralPath 'release-assets' -File | Where-Object { $_.Extension -in @('.msi', '.msixupload') })
if (-not ($assets | Where-Object Extension -eq '.msi')) { throw 'No standalone MSI was produced.' }
if (-not ($assets | Where-Object Extension -eq '.msixupload')) { throw 'No Microsoft Store upload package was produced.' }

$headers = @{
  Authorization = "Bearer $env:GH_TOKEN"
  Accept = 'application/vnd.github+json'
  'X-GitHub-Api-Version' = '2022-11-28'
}
$repo = 'Mandracord/Vanaportal-patcher'
$api = "https://api.github.com/repos/$repo"
$release = $null
try {
  $release = Invoke-RestMethod -Method Get -Uri "$api/releases/tags/$tag" -Headers $headers
} catch {
  $status = [int]$_.Exception.Response.StatusCode
  if ($status -ne 404) { throw }
}

if (-not $release) {
  $body = @{
    tag_name = $tag
    target_commitish = $env:RELEASE_SHA
    name = "Vana Portal Patcher $version"
    body = "Automated Jenkins release $env:BUILD_NUMBER. Includes the standalone MSI and Microsoft Store upload package."
    draft = $false
    prerelease = $false
  } | ConvertTo-Json
  $release = Invoke-RestMethod -Method Post -Uri "$api/releases" -Headers $headers `
    -ContentType 'application/json' -Body $body
}

$uploadBase = $release.upload_url -replace '\{\?name,label\}$', ''
foreach ($asset in $assets) {
  $existing = @($release.assets | Where-Object name -eq $asset.Name)
  foreach ($oldAsset in $existing) {
    Invoke-RestMethod -Method Delete -Uri "$api/releases/assets/$($oldAsset.id)" -Headers $headers
  }
  $name = [uri]::EscapeDataString($asset.Name)
  Invoke-RestMethod -Method Post -Uri "${uploadBase}?name=$name" -Headers $headers `
    -ContentType 'application/octet-stream' -InFile $asset.FullName | Out-Null
  Write-Host "Uploaded $($asset.Name) to $tag"
}
