# Builds ModelGuard 1.0 and ModelGuard 2.0 in Release and zips them in the layout of the Revit 2025 add-ins folder.
# Output: dist\ModelGuard-Revit2025.zip
#   ModelGuard.addin  + ModelGuard\ModelGuard.dll    (1.0)
#   ModelGuard2.addin + ModelGuard2\ModelGuard2.dll  (2.0)
$ErrorActionPreference = "Stop"
$root    = Split-Path $PSScriptRoot -Parent
$dist    = Join-Path $root "dist"
$staging = Join-Path $dist "staging"
Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue

foreach ($name in @("ModelGuard", "ModelGuard2")) {
    dotnet build (Join-Path $root "src\$name\$name.csproj") -c Release
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $name" }

    $out = Join-Path $root "src\$name\bin\Release\net8.0-windows"
    New-Item -ItemType Directory -Force (Join-Path $staging $name) | Out-Null
    Copy-Item (Join-Path $out "$name.addin") $staging
    Copy-Item (Join-Path $out "$name.dll") (Join-Path $staging $name)
}

Copy-Item (Join-Path $root "LICENSE") (Join-Path $staging "ModelGuard-LICENSE.txt")

$zip = Join-Path $dist "ModelGuard-Revit2025.zip"
Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $zip -Force
Remove-Item $staging -Recurse -Force
Write-Host "Packaged $zip"
