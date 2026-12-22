# Builds the RavenCouriers plugin and deploys it to the Raven Couriers test profile.
# Usage: .\build.ps1            (build and deploy)
#        .\build.ps1 -NoDeploy  (build only)
param(
    [switch]$NoDeploy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\RavenCouriers\RavenCouriers.csproj'
$profile = 'C:\Users\magni\AppData\Roaming\com.kesomannen.gale\valheim\profiles\Raven Couriers test profile'
$pluginDir = Join-Path $profile 'BepInEx\plugins\RavenCouriers'
$spikeDir = Join-Path $profile 'BepInEx\plugins\RavenCouriers.Spike'

dotnet build $project -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$dll = Join-Path $root 'src\RavenCouriers\bin\Release\netstandard2.1\RavenCouriers.dll'
if (-not (Test-Path $dll)) { throw "Built DLL not found: $dll" }

if ($NoDeploy) {
    Write-Output "Built (not deployed): $dll"
    exit 0
}

# The spike and the real plugin both register RC_Coop. Refuse to deploy over the spike.
if (Test-Path $spikeDir) {
    throw "The spike is still installed at $spikeDir. Remove that folder first, then rerun this script."
}

New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item $dll (Join-Path $pluginDir 'RavenCouriers.dll') -Force
Copy-Item (Join-Path $root 'src\RavenCouriers\Assets\Fonts\arabella\1001fonts-arabella-eula.txt') (Join-Path $pluginDir 'Arabella-EULA.txt') -Force
Write-Output "Deployed to $pluginDir"
