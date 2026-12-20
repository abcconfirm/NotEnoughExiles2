# Publish a self-contained Windows x64 executable with .\publish.ps1
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# A running overlay locks publish/POE2Radar.Overlay.exe; fail early with a clear message.
# The published exe gets a random name each build, so match any process running from publish/.
$publishDir = [System.IO.Path]::GetFullPath((Join-Path $root "publish"))
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object {
    try { $_.Path -and $_.Path.StartsWith($publishDir, [System.StringComparison]::OrdinalIgnoreCase) }
    catch { $false }
}
if ($running) {
    $pids = ($running | ForEach-Object { $_.Id }) -join ", "
    throw "POE2Radar is still running from publish/ (PID $pids). Close the overlay first (F9 or tray icon -> Exit), then run publish.ps1 again."
}

# Clear old exe names so publish/ only contains this build's randomized executable.
if (Test-Path -LiteralPath $publishDir) {
    Get-ChildItem -LiteralPath $publishDir -Filter "*.exe" -File -ErrorAction SilentlyContinue | Remove-Item -Force
}

# Randomize the executable/assembly identity and version metadata for this build.
$appName = [Guid]::NewGuid().ToString("N").Substring(0, 10)
$exeName = "$appName.exe"
dotnet publish "$root/src/POE2Radar.Overlay/POE2Radar.Overlay.csproj" `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:RandomAppName=$appName `
    -p:DebugType=none -p:DebugSymbols=false `
    -p:Deterministic=true -p:ContinuousIntegrationBuild=true `
    -o "$publishDir"
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

# Belt-and-suspenders: never ship .pdb (they embed the build path / dev username).
Remove-Item "$publishDir/*.pdb" -Force -ErrorAction SilentlyContinue

$builtExe = Join-Path $publishDir $exeName
if (!(Test-Path -LiteralPath $builtExe)) {
    $anyExe = Get-ChildItem -LiteralPath $publishDir -Filter "*.exe" -File -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $anyExe) { throw "Expected published executable not found in $publishDir" }
    Move-Item -LiteralPath $anyExe.FullName -Destination $builtExe -Force
}

Copy-Item "$root/README.md", "$root/LICENSE" "$publishDir/" -Force
Write-Host "Built: $builtExe"
