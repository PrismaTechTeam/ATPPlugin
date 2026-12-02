<#
.SYNOPSIS
    Build + package + upload a Service Contract Photocopier plug-in release to S3.

.DESCRIPTION
    Every AutoCount that runs the plug-in checks s3://prisma-atp-updates/atp/plugin/latest.json
    (ScpPluginUpdater). When the version there is newer than the one installed in the book, it
    downloads the .app, checks its SHA256, installs it into the book and tells the user to log
    out and log in again.

    This script:
      1. checks the version is the same in PluginMain.cs, AssemblyInfo.cs, the .appp and
         PLUGIN_CONFIG.md (bump all four first -- a release with the old number is never picked up);
      2. rebuilds the .app (_build-app-only.bat);
      3. uploads it as atp/plugin/ServiceContractPhotocopier-<version>-<hash16>.app;
      4. uploads atp/plugin/latest.json LAST, so no PC sees the manifest before its file exists;
      5. keeps the newest $KeepCount .app files.

    Uploading latest.json is what releases it: from then on every customer PC updates itself
    within the hour. Use -NoUpload for a dry run.

.EXAMPLE
    .\release-plugin.ps1

.EXAMPLE
    .\release-plugin.ps1 -NoUpload
#>
[CmdletBinding()]
param(
    [string]$Bucket    = "prisma-atp-updates",
    [string]$Prefix    = "atp/plugin",
    [string]$Region    = "ap-southeast-5",
    [int]   $KeepCount = 5,
    [switch]$NoBuild,
    [switch]$NoUpload
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$app = Join-Path $PSScriptRoot "ServiceContractPhotocopier\ServiceContractPhotocopier.app"

# -- 1. Version, the same everywhere ----------------------------------------
function Grab($path, $pattern) {
    $m = Select-String -Path $path -Pattern $pattern | Select-Object -First 1
    if (-not $m) { throw "No version found in $path" }
    return $m.Matches[0].Groups[1].Value
}
$versions = [ordered]@{
    "PluginMain.cs"     = Grab "ServiceContractPhotocopier\Classes\PluginMain.cs" 'PLUGIN_VERSION\s*=\s*"([\d\.]+)"'
    "AssemblyInfo.cs"   = Grab "ServiceContractPhotocopier\Properties\AssemblyInfo.cs" 'AssemblyVersion\("([\d\.]+)"\)'
    ".appp"             = Grab "ServiceContractPhotocopier\ServiceContractPhotocopier.appp" '<Version>([\d\.]+)</Version>'
    "PLUGIN_CONFIG.md"  = Grab "PLUGIN_CONFIG.md" '\*\*Version:\*\*\s*([\d\.]+)'
}
$Version = $versions["PluginMain.cs"]
$versions.GetEnumerator() | ForEach-Object { Write-Host ("  {0,-18} {1}" -f $_.Key, $_.Value) }
if (@($versions.Values | Select-Object -Unique).Count -ne 1) { throw "The versions differ -- make them the same first." }

Write-Host "=== Plug-in release $Version ===" -ForegroundColor Cyan

# Refuse to publish a version that is not newer than the one already out.
$manifestUrl = "https://$Bucket.s3.$Region.amazonaws.com/$Prefix/latest.json"
try {
    $current = Invoke-RestMethod -Uri $manifestUrl -Headers @{ "Cache-Control" = "no-cache" }
    Write-Host "  on S3 now: $($current.version)"
    if ([version]$Version -le [version]$current.version) {
        throw "Version $Version is not newer than $($current.version) on S3 -- bump it first."
    }
} catch [System.Net.WebException] {
    Write-Host "  no latest.json on S3 yet (first release)"
}

# -- 2. Build the .app -------------------------------------------------------
if ($NoBuild) {
    Write-Host "`n[1/4] Skipping build (-NoBuild)" -ForegroundColor DarkYellow
} else {
    Write-Host "`n[1/4] Building the .app..." -ForegroundColor Yellow
    & cmd /c "`"$PSScriptRoot\_build-app-only.bat`""
    if ($LASTEXITCODE -ne 0) { throw "_build-app-only.bat failed" }
}
if (-not (Test-Path $app)) { throw "No .app at $app" }

# -- 3. Hash + manifest ------------------------------------------------------
Write-Host "`n[2/4] Hashing..." -ForegroundColor Yellow
$hashFull  = (Get-FileHash $app -Algorithm SHA256).Hash.ToLower()
$finalName = "ServiceContractPhotocopier-$Version-$($hashFull.Substring(0, 16)).app"
$sizeBytes = (Get-Item $app).Length
Write-Host ("  {0} ({1:N0} bytes)" -f $finalName, $sizeBytes)

$outputRoot = Join-Path $PSScriptRoot "release-output\plugin"
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
Copy-Item $app (Join-Path $outputRoot $finalName) -Force

$downloadUrl = "https://$Bucket.s3.$Region.amazonaws.com/$Prefix/$finalName"
$manifest = [ordered]@{
    version     = $Version
    releaseDate = (Get-Date -Format "yyyy-MM-dd")
    downloadUrl = $downloadUrl
    sha256      = $hashFull
    sizeBytes   = $sizeBytes
}
$manifestPath = Join-Path $outputRoot "latest.json"
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 3),
    (New-Object System.Text.UTF8Encoding $false))

# -- 4. Upload: the .app first, the manifest last ----------------------------
if ($NoUpload) {
    Write-Host "`n[3/4] Skipping upload (-NoUpload)" -ForegroundColor DarkYellow
} else {
    Write-Host "`n[3/4] Uploading to s3://$Bucket/$Prefix/" -ForegroundColor Yellow
    aws s3 cp (Join-Path $outputRoot $finalName) "s3://$Bucket/$Prefix/$finalName" `
        --content-type "application/octet-stream" --no-progress
    if ($LASTEXITCODE -ne 0) { throw "S3 upload (.app) failed" }
    aws s3 cp $manifestPath "s3://$Bucket/$Prefix/latest.json" `
        --content-type "application/json" --cache-control "no-cache, max-age=0" --no-progress
    if ($LASTEXITCODE -ne 0) { throw "S3 upload (manifest) failed" }
}

# -- 5. Keep the newest $KeepCount .app files --------------------------------
if (-not $NoUpload) {
    Write-Host "`n[4/4] Keeping the newest $KeepCount .app files..." -ForegroundColor Yellow
    $items = aws s3api list-objects-v2 --bucket $Bucket --prefix "$Prefix/ServiceContractPhotocopier-" `
        --query "Contents[?ends_with(Key, '.app')].{Key:Key,Date:LastModified}" --output json | ConvertFrom-Json
    $old = @($items) | Where-Object { $_ } | Sort-Object { [datetime]$_.Date } -Descending | Select-Object -Skip $KeepCount
    foreach ($o in $old) { aws s3 rm "s3://$Bucket/$($o.Key)"; Write-Host "  deleted $($o.Key)" }
}

Write-Host "`n=== DONE ===" -ForegroundColor Green
Write-Host "Version:  $Version"
Write-Host "SHA256:   $hashFull"
Write-Host "Manifest: $manifestPath"
if (-not $NoUpload) {
    Write-Host "Download: $downloadUrl"
    Write-Host "Manifest: $manifestUrl"
}
