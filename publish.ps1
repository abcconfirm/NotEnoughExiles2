# Publish a self-contained Windows x64 executable with .\publish.ps1
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$ReleaseVersion,
    [switch]$Upload,
    [string]$Notes
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$publishDir = Join-Path $root "publish"
$releaseArgs = @()
if ($Upload -and !$ReleaseVersion) { throw "Specify -ReleaseVersion X.Y.Z to upload." }
if ($ReleaseVersion) {
    $repo = "abcconfirm/NotEnoughExiles2"
    # The key predates the rename. Installed clients trust it, so keep its name.
    $keyName = "POE2Radar.Release.abcconfirm"
    if (![Security.Cryptography.CngKey]::Exists($keyName)) { throw "Missing local Windows release signing key." }
    $commit = git -C $root rev-parse HEAD
    if ($LASTEXITCODE) { throw "Cannot identify release commit." }
    if ($Upload) {
        $changes = git -C $root status --porcelain
        if ($LASTEXITCODE -or $changes) { throw "Upload requires a clean checkout." }
        $latest = gh api "repos/$repo/releases/latest" --jq .tag_name
        if ($LASTEXITCODE -or [version]$ReleaseVersion -le [version]$latest.TrimStart('v')) { throw "Choose a version newer than $latest." }
    }
    dotnet build "$root/NotEnoughExiles2.slnx" -c Release
    if ($LASTEXITCODE) { throw "Release build failed." }
    dotnet run --project "$root/tests/MarketAndAtlas" -c Release
    if ($LASTEXITCODE) { throw "Regression tests failed." }
    $publishDir = Join-Path $publishDir "v$ReleaseVersion"
    $releaseArgs = @("-p:Version=$ReleaseVersion", "-p:RadarRelease=true")
} else {
    # Ordinary local builds retain their original randomized filename and never install updates.
    $running = Get-Process -ErrorAction SilentlyContinue | Where-Object {
        try { $_.Path -and [IO.Path]::GetDirectoryName($_.Path) -eq $publishDir }
        catch { $false }
    }
    if ($running) { throw "Close the overlay running in publish/ before rebuilding it." }
    if (Test-Path -LiteralPath $publishDir) {
        Get-ChildItem -LiteralPath $publishDir -Filter "*.exe" -File | Remove-Item -Force
    }
}

# Randomize the executable/assembly identity and version metadata for this build.
$appName = [Guid]::NewGuid().ToString("N").Substring(0, 10)
$exeName = "$appName.exe"
dotnet publish "$root/src/NotEnoughExiles2.Overlay/NotEnoughExiles2.Overlay.csproj" `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:RandomAppName=$appName `
    -p:DebugType=none -p:DebugSymbols=false `
    -p:Deterministic=true -p:ContinuousIntegrationBuild=true `
    @releaseArgs -o "$publishDir"
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

# Belt-and-suspenders: never ship .pdb (they embed the build path / dev username).
Remove-Item "$publishDir/*.pdb" -Force -ErrorAction SilentlyContinue

$builtExe = Join-Path $publishDir $exeName
if (!(Test-Path -LiteralPath $builtExe)) { throw "Missing published executable." }
if (!$ReleaseVersion) {
    Copy-Item "$root/README.md", "$root/LICENSE" "$publishDir/" -Force
    Write-Host "Built: $builtExe"
    return
}

if ((Get-Item -LiteralPath $builtExe).VersionInfo.ProductVersion -ne "$ReleaseVersion+$commit") {
    throw "Published executable does not match the release version and commit."
}

# Sign the version and uppercase SHA-256 separated by a single LF.
$exe = Join-Path $publishDir "NotEnoughExiles2.exe"
Move-Item -LiteralPath $builtExe -Destination $exe -Force
# Clients up to v0.23.1 download the update under this name.
$legacyExe = Join-Path $publishDir "POE2Radar.exe"
Copy-Item -LiteralPath $exe -Destination $legacyExe -Force
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$data = [Text.Encoding]::UTF8.GetBytes("$ReleaseVersion`n$hash")
$key = [Security.Cryptography.CngKey]::Open($keyName)
$signer = [Security.Cryptography.ECDsaCng]::new($key)
try {
    $signature = $signer.SignData($data, [Security.Cryptography.HashAlgorithmName]::SHA256)
} finally {
    $signer.Dispose()
    $key.Dispose()
}
$json = @{ Version=$ReleaseVersion; Sha256=$hash; Signature=[Convert]::ToBase64String($signature) } | ConvertTo-Json
$manifest = Join-Path $publishDir "update.json"
[IO.File]::WriteAllText($manifest, $json, [Text.UTF8Encoding]::new($false))

# Verify with the same public key and manifest reader that installed clients use.
$previousVersion = $env:VERSION
Push-Location -LiteralPath $publishDir
try {
    $env:VERSION = $ReleaseVersion
    dotnet "$root/tests/MarketAndAtlas/bin/Release/net10.0-windows/MarketAndAtlas.dll" --verify-update
    if ($LASTEXITCODE) { throw "Release verification failed." }
} finally {
    $env:VERSION = $previousVersion
    Pop-Location
}
Write-Host "Verified $exe ($hash)"
if ($Upload) {
    $main = gh api "repos/$repo/commits/main" --jq .sha
    if ($LASTEXITCODE -or $main -ne $commit) { throw "Upload requires the current GitHub main commit." }
    $changes = git -C $root status --porcelain
    if ($LASTEXITCODE -or $changes -or (git -C $root rev-parse HEAD) -ne $commit) { throw "Upload requires a clean, unchanged checkout." }
    $noteArgs = @("--generate-notes")
    if ($Notes) {
        # Windows PowerShell breaks arguments that contain double quotes, so pass the text as a file.
        $notesFile = Join-Path $publishDir "notes.md"
        [IO.File]::WriteAllText($notesFile, $Notes)
        $noteArgs = @("--notes-file", $notesFile)
    }
    gh release create "v$ReleaseVersion" $exe $legacyExe $manifest --repo $repo --target $commit --latest @noteArgs
    if ($LASTEXITCODE) { throw "Release upload failed." }
}
