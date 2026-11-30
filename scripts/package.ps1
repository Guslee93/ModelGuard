# Builds ModelGuard in Release and zips it in the layout of the Revit 2025 add-ins folder.
# Output: dist\ModelGuard-Revit2025.zip (ModelGuard.addin + ModelGuard\ModelGuard.dll)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

dotnet build (Join-Path $root "src\ModelGuard\ModelGuard.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

$out     = Join-Path $root "src\ModelGuard\bin\Release\net8.0-windows"
$dist    = Join-Path $root "dist"
$staging = Join-Path $dist "staging"
Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force (Join-Path $staging "ModelGuard") | Out-Null

Copy-Item (Join-Path $out "ModelGuard.addin") $staging
Copy-Item (Join-Path $out "ModelGuard.dll") (Join-Path $staging "ModelGuard")

$zip = Join-Path $dist "ModelGuard-Revit2025.zip"
Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $zip -Force
Remove-Item $staging -Recurse -Force
Write-Host "Packaged $zip"
