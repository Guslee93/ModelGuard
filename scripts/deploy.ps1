# Builds ModelGuard 1.0 and ModelGuard 2.0 and copies both into the Revit 2025 add-ins folder.
# They install side by side: ModelGuard\ModelGuard.dll and ModelGuard2\ModelGuard2.dll, each with its own .addin.
# Also removes the old ModelGuard.TestSetup add-in (test-data buttons) if an earlier deploy left it there.
# Revit must be closed: it locks the DLLs while running.
$ErrorActionPreference = "Stop"
$root   = Split-Path $PSScriptRoot -Parent
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\2025"

if (Get-Process Revit -ErrorAction SilentlyContinue) {
    throw "Revit is running. Close Revit, then run this script again."
}

foreach ($name in @("ModelGuard", "ModelGuard2")) {
    dotnet build (Join-Path $root "src\$name\$name.csproj") -c Release
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $name" }

    $out    = Join-Path $root "src\$name\bin\Release\net8.0-windows"
    $target = Join-Path $addins $name
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item (Join-Path $out "$name.dll") $target -Force
    Copy-Item (Join-Path $out "$name.addin") $addins -Force
    Write-Host "Deployed $name"
}

# The global settings file lives next to each DLL. Start 2.0 with 1.0's settings so both check the same things;
# after that each keeps its own copy (project settings next to the model are shared by both).
$settings1 = Join-Path $addins "ModelGuard\ModelGuard.settings.json"
$settings2 = Join-Path $addins "ModelGuard2\ModelGuard.settings.json"
if ((Test-Path -LiteralPath $settings1) -and -not (Test-Path -LiteralPath $settings2)) {
    Copy-Item -LiteralPath $settings1 $settings2
    Write-Host "Copied ModelGuard 1.0 global settings to ModelGuard 2.0"
}

foreach ($old in @((Join-Path $addins "ModelGuard.TestSetup.addin"), (Join-Path $addins "ModelGuard.TestSetup"))) {
    if (Test-Path -LiteralPath $old) {
        Remove-Item -LiteralPath $old -Recurse -Force
        Write-Host "Removed old test add-in: $old"
    }
}
