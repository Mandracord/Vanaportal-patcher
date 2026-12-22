param(
    [ValidateSet("Debug", "Release")][string]$Configuration = "Release",
    [switch]$Run
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "VanaportalPatcher.csproj"

dotnet restore $project
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed with exit code $LASTEXITCODE" }

dotnet build $project --configuration $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

$exe = Join-Path $PSScriptRoot "bin\$Configuration\net10.0-windows10.0.19041.0\VanaportalPatcher.exe"
Write-Host "Build complete: $exe"
if ($Run -and (Test-Path $exe)) { Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) }
