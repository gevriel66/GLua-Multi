param(
    [string]$Version = "",
    [switch]$SkipTests,
    [switch]$NoZip
)

# Builds a release: optional smoke test, single-file publish to dist\GLuaMulti,
# copied docs/logo/license, a portable zip named dist\GLuaMulti-<Version>-portable.zip and SHA256SUMS.txt.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$csproj = Join-Path $root "src\GLuaMulti\GLuaMulti.csproj"
[xml]$xml = Get-Content $csproj -Raw
$csprojVersion = @($xml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ }) | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($Version)) { $Version = $csprojVersion }
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "Invalid version '$Version' (expected semver like 0.1.0 or 0.1.0-beta.1)."
}
if ($Version -ne $csprojVersion) {
    Write-Host "Warning: publish version $Version differs from csproj Version $csprojVersion."
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$dotnet = Join-Path $root ".dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

Get-Process -Name GLuaMulti, RobloxPlayerBeta*, RobloxCrashHandler -ErrorAction SilentlyContinue |
    Stop-Process -Force -ErrorAction SilentlyContinue

if (-not $SkipTests) {
    Write-Host "== smoke test =="
    & $dotnet run --project (Join-Path $root "tests\CoreSmoke\CoreSmoke.csproj") -c Release -v quiet
    if ($LASTEXITCODE -ne 0) { throw "CoreSmoke failed (exit $LASTEXITCODE)." }
}

$out = Join-Path $root "dist\GLuaMulti"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "== publish $Version =="
& $dotnet publish $csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
    "-p:Version=$Version" "-p:InformationalVersion=$Version" -o $out -v minimal
if ($LASTEXITCODE -ne 0) { throw "Publish failed (exit $LASTEXITCODE)." }

Copy-Item (Join-Path $root "README.md") $out -Force
Copy-Item (Join-Path $root "CHANGELOG.md") $out -Force
Copy-Item (Join-Path $root "LICENSE") $out -Force
Copy-Item (Join-Path $root "assets\glua-logo.png") $out -Force

$standalone = Join-Path $root "dist\GLuaMulti-$Version.exe"
Copy-Item (Join-Path $out "GLuaMulti.exe") $standalone -Force

if (-not $NoZip) {
    $zip = Join-Path $root "dist\GLuaMulti-$Version-portable.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $out "*") -DestinationPath $zip
    Write-Host "zip: $zip"
}

$sums = Join-Path $root "dist\SHA256SUMS.txt"
$lines = @()
$lines += "$((Get-FileHash $standalone -Algorithm SHA256).Hash.ToLowerInvariant())  GLuaMulti-$Version.exe"
if (-not $NoZip) {
    $lines += "$((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant())  GLuaMulti-$Version-portable.zip"
}
Set-Content -Path $sums -Value $lines -Encoding ASCII

Write-Host "done: $out (v$Version)"
