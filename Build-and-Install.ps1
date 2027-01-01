param(
  [string]$GamePath = "C:\SPT5",
  [switch]$BuildOnly
)
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$GamePath = (Resolve-Path -LiteralPath $GamePath).Path
if (!(Test-Path -LiteralPath (Join-Path $GamePath "EscapeFromTarkov.exe"))) { throw "GamePath must contain EscapeFromTarkov.exe." }
if (!(Test-Path -LiteralPath (Join-Path $GamePath "BepInEx\interop\CommonExtensions.dll"))) { throw "Run SPT once to generate BepInEx interop assemblies." }
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "Install .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 first." }
if (!((dotnet --list-sdks) -match '^10\.' )) { throw ".NET 10 SDK is required." }
if (!$BuildOnly -and (Get-Process EscapeFromTarkov -ErrorAction SilentlyContinue)) { throw "Close the game before installing." }
Write-Host "Running index tests..."
if ($BuildOnly) {
  dotnet run --project (Join-Path $Root "tests\Tests.csproj") -c Release
} else {
  dotnet run --project (Join-Path $Root "tests\Tests.csproj") -c Release -- --game-path $GamePath
}
if ($LASTEXITCODE -ne 0) { throw "Index tests failed; nothing installed." }
Write-Host "Building client plugin..."
dotnet build (Join-Path $Root "src\UniversalSearch.csproj") -c Release "-p:GamePath=$GamePath"
if ($LASTEXITCODE -ne 0) { throw "Build failed; nothing installed." }
$out = Join-Path $Root "src\bin\Release\net10.0\SPT.UniversalSearch.dll"
if (!(Test-Path -LiteralPath $out)) { throw "DLL not produced." }
if ($BuildOnly) { Write-Host "Build complete: $out"; return }
$dest = Join-Path $GamePath "BepInEx\plugins\UniversalSearch"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -LiteralPath $out -Destination $dest -Force
if (!(Test-Path -LiteralPath (Join-Path $dest "aliases.json"))) { Copy-Item -LiteralPath (Join-Path $Root "aliases.json") -Destination $dest }
Copy-Item -LiteralPath (Join-Path $Root "OPENCC-LICENSE.txt") -Destination $dest -Force
Copy-Item -LiteralPath (Join-Path $Root "THIRD-PARTY-NOTICES.txt") -Destination $dest -Force
Write-Host "Installed: $dest"
Write-Host "Locale data will be read directly from the original game installation. No JSON copied."
Write-Host "Launch SPT, set language to Simplified Chinese, and test GPU / 显卡 / 顯示卡 in flea market."
