param(
    [string]$GamePath = "C:\SPT5"
)
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
# Run the same tests and build as the source installer, without installing.
& (Join-Path $Root "Build-and-Install.ps1") -GamePath $GamePath -BuildOnly
$out = Join-Path $Root "src\bin\Release\net10.0\SPT.UniversalSearch.dll"
if (!(Test-Path -LiteralPath $out -PathType Leaf)) { throw "Plugin DLL not found." }
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $Root "src\UniversalSearch.csproj"))).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected project version." }
$artifacts = Join-Path $Root "artifacts"
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$zip = Join-Path $artifacts "SPT-UniversalSearch-$version-Alpha-Client.zip"
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("UniversalSearch-" + [Guid]::NewGuid().ToString("N"))
try {
    $plugin = Join-Path $stage "BepInEx\plugins\UniversalSearch"
    New-Item -ItemType Directory -Force -Path $plugin | Out-Null
    Copy-Item -LiteralPath $out -Destination $plugin
    foreach ($name in @("aliases.json","OPENCC-LICENSE.txt","THIRD-PARTY-NOTICES.txt")) {
        Copy-Item -LiteralPath (Join-Path $Root $name) -Destination $plugin
    }
    Copy-Item -LiteralPath (Join-Path $Root "INSTALL.md") -Destination $stage
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -Force
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $actual = @($archive.Entries | Where-Object { $_.Name } | ForEach-Object { $_.FullName.Replace('\','/') })
        $expected = @("INSTALL.md","BepInEx/plugins/UniversalSearch/SPT.UniversalSearch.dll",
            "BepInEx/plugins/UniversalSearch/aliases.json","BepInEx/plugins/UniversalSearch/OPENCC-LICENSE.txt",
            "BepInEx/plugins/UniversalSearch/THIRD-PARTY-NOTICES.txt")
        if (@(Compare-Object ($actual | Sort-Object) ($expected | Sort-Object)).Count -ne 0) {
            throw "Package contents do not match the expected release files."
        }
    } finally { $archive.Dispose() }
    Write-Host "Client package: $zip"
    Write-Host "SHA-256: $((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash)"
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
