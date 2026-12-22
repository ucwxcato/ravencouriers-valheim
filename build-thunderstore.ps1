# Builds a team-neutral Thunderstore package for RavenCouriers.
# Usage: .\build-thunderstore.ps1
#        .\build-thunderstore.ps1 -SkipBuild
#        .\build-thunderstore.ps1 -CheckImageUrls
param(
    [switch]$SkipBuild,
    [switch]$CheckImageUrls
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$metadata = Join-Path $root 'Thunderstore'
$artifactRoot = Join-Path $root 'artifacts\Thunderstore'
$stage = Join-Path $artifactRoot 'package'
$pluginStage = Join-Path $stage 'plugins\RavenCouriers'
$manifestPath = Join-Path $metadata 'manifest.json'
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$zip = Join-Path $artifactRoot ("RavenCouriers-" + $manifest.version_number + ".zip")

if (-not $SkipBuild) {
    & (Join-Path $root 'build.ps1') -NoDeploy
    if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }
}

$dll = Join-Path $root 'src\RavenCouriers\bin\Release\netstandard2.1\RavenCouriers.dll'
$icon = Join-Path $metadata 'icon.png'
$readmePath = Join-Path $root 'README.md'
$eula = Join-Path $root 'src\RavenCouriers\Assets\Fonts\arabella\1001fonts-arabella-eula.txt'
foreach ($required in @($dll, $icon, $readmePath, $eula, $manifestPath)) {
    if (-not (Test-Path $required)) { throw "Required package file is missing: $required" }
}

if ($manifest.name -notmatch '^[A-Za-z0-9_]+$') { throw 'Manifest name contains characters Thunderstore does not allow.' }
if ($manifest.version_number -notmatch '^\d+\.\d+\.\d+$') { throw 'Manifest version must use Major.Minor.Patch.' }
if ($manifest.description.Length -gt 250) { throw 'Manifest description is longer than 250 characters.' }

Add-Type -AssemblyName System.Drawing
$image = [System.Drawing.Image]::FromFile($icon)
try {
    if ($image.Width -ne 256 -or $image.Height -ne 256) { throw 'Thunderstore icon must be exactly 256x256.' }
} finally {
    $image.Dispose()
}

$readme = Get-Content $readmePath -Raw
if ($readme.Contains([char]0x2014) -or $readme.Contains([char]0x2013)) {
    throw 'README contains an em dash or en dash. Rewrite it before packaging.'
}
if ($readme -match '!\[[^\]]*\]\((?!https://)') {
    throw 'Every README image must use a public https:// URL. Thunderstore does not serve images from the zip.'
}
if ($CheckImageUrls) {
    $imageUrls = [regex]::Matches($readme, '!\[[^\]]*\]\((https://[^)]+)\)') | ForEach-Object { $_.Groups[1].Value }
    foreach ($url in $imageUrls) {
        $response = Invoke-WebRequest -Uri $url -Method Head -UseBasicParsing -TimeoutSec 20
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
            throw "README image is not publicly reachable: $url"
        }
        Write-Output "Image OK: $url"
    }
}

Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $pluginStage | Out-Null
Copy-Item $dll (Join-Path $pluginStage 'RavenCouriers.dll') -Force
Copy-Item $eula (Join-Path $pluginStage 'Arabella-EULA.txt') -Force
Copy-Item $manifestPath (Join-Path $stage 'manifest.json') -Force
Copy-Item $icon (Join-Path $stage 'icon.png') -Force
Copy-Item $readmePath (Join-Path $stage 'README.md') -Force
Copy-Item (Join-Path $metadata 'CHANGELOG.md') (Join-Path $stage 'CHANGELOG.md') -Force

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $stage -Recurse -File) {
        $entryName = $file.FullName.Substring($stage.Length).TrimStart('\').Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $archive.Dispose()
}

$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entries = @($archive.Entries | ForEach-Object { $_.FullName })
    foreach ($requiredEntry in @('icon.png', 'README.md', 'manifest.json', 'CHANGELOG.md', 'plugins/RavenCouriers/RavenCouriers.dll', 'plugins/RavenCouriers/Arabella-EULA.txt')) {
        if ($entries -notcontains $requiredEntry) { throw "Built zip is missing $requiredEntry" }
    }
} finally {
    $archive.Dispose()
}

Write-Output "Built Thunderstore package: $zip"
Write-Output ("Size: {0:N1} KB" -f ((Get-Item $zip).Length / 1KB))