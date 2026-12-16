param(
    [string]$Configuration = "Release",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$modDir = $PSScriptRoot
$tfm = "net11.0-windows10.0.19041.0"
$bin = Join-Path $modDir "bin\$Configuration\$tfm"
$spec = Get-Content (Join-Path $modDir "pack.json") -Raw | ConvertFrom-Json
$stage = Join-Path $modDir "stage"
$dist = Join-Path $modDir "dist"
$zip = Join-Path $dist "$($spec.id)-$($spec.version).zip"

if (-not $SkipBuild) {
    dotnet build (Join-Path $modDir "TokenMayCry.csproj") -c $Configuration --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Assets"), $dist | Out-Null

Copy-Item (Join-Path $bin $spec.assembly) $stage
Copy-Item (Join-Path $modDir "Assets\Icon.svg") (Join-Path $stage "Assets")
Copy-Item (Join-Path $modDir "README.md") $stage
Copy-Item (Join-Path $modDir "LICENSE") $stage

# ModPacker builds mod.json through the host's own Packaging assembly, validates it,
# then zips the staged directory.
dotnet run --project (Join-Path $modDir "tools\ModPacker\ModPacker.csproj") -c Release -- $modDir $stage $zip
if ($LASTEXITCODE -ne 0) { throw "pack failed" }

Write-Host "Staged : $stage"
Write-Host "Package: $zip"