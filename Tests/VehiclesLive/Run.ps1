param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysVehiclesLive'),
    # just the jalopy's radar and buster holder, no driving around.
    [switch]$Holder
)
$env:GPHYS_LIVE_HOLDER = if ($Holder) { '1' } else { '' }
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$g = 'Assets/BundledAssets/GPhys'
foreach ($d in 'Assets/Editor', 'Assets/LiveScripts', 'ProjectSettings', 'Packages') { New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $d) | Out-Null }
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset', 'NavMeshAreas.asset', 'DynamicsManager.asset', 'TimeManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$assets = & python -I (Join-Path $PSScriptRoot '../Walkers/collect_deps.py') $UnityProject 'BundledAssets/GPhys/Prefabs/Jalopy_P.prefab' `
    'BundledAssets/GPhys/Prefabs/ScoutCar_P.prefab' 'BundledAssets/GPhys/Prefabs/StriderBuster_P.prefab' 'BundledAssets/GPhys/Materials/radar/icon_lambda.png' `
    'BundledAssets/GPhys/Materials/radar/icon_buster.png' 'BundledAssets/GPhys/Materials/radar/icon_strider.png' 'BundledAssets/GPhys/Materials/radar/icon_dog.png' 'BundledAssets/GPhys/Materials/radar/icon_base.png' 'BundledAssets/GPhys/Renderer/URP-HighFidelity.asset' 'Settings/URP-Balanced.asset' 'Settings/URP-Performant.asset'
if ($LASTEXITCODE -ne 0) { throw 'Could not collect the prefab dependencies.' }
foreach ($relative in $assets) {
    $source = Join-Path $UnityProject $relative
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
    if ($relative -match '\.cs$') { continue }
    $destination = Join-Path $Fixture $relative
    New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $destination -Force
    if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" -Force }
}
$dependencies = [ordered]@{}
foreach ($name in 'ai', 'imageconversion', 'physics', 'animation', 'ui', 'imgui', 'terrain', 'terrainphysics', 'jsonserialize', 'particlesystem', 'director', 'audio', 'subsystems', 'xr', 'vehicles', 'vr') {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'ai.navigation', 'animation.rigging', 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'shadergraph', 'searcher', 'inputsystem') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if ($package) { $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\', '/') }
}
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')

$live = Join-Path $Fixture 'Assets/LiveScripts'
Set-Content -LiteralPath (Join-Path $Fixture "Assets/csc.rsp") -Value "-langversion:10"
Copy-Item "$repo/GPhys/Abstracts/GVehicle.cs", "$repo/GPhys/Types/Objects/Vehicles/Jalopy.cs", "$repo/GPhys/Types/Objects/Vehicles/JalopyRadar.cs", "$repo/GPhys/Types/RadarSystem.cs", "$repo/GPhys/Types/Objects/StriderBuster.cs", "$repo/GPhys/Types/Objects/SomethingThatsAgainstStriders.cs", "$repo/GPhys/Types/Objects/Vehicles/ScoutCar.cs", "$PSScriptRoot/VehiclesLiveStubs.cs" -Destination $live -Force
Copy-Item "$PSScriptRoot/VehiclesLiveFixture.cs" -Destination "$Fixture/Assets/Editor" -Force
$log = Join-Path $Fixture 'vehicles-live.log'
foreach ($f in 'live-report.txt', 'live-frames.txt', 'live-trace.txt') { Remove-Item -LiteralPath (Join-Path $Fixture $f) -ErrorAction SilentlyContinue }
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', 'VehiclesLiveFixture.Run', '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 900 -ErrorAction SilentlyContinue
if (!$process.HasExited) { Stop-Process -Id $process.Id -Force }
$compile = Select-String -LiteralPath $log -Pattern 'error CS\d+' | Select-Object -First 10
if ($compile) { $compile | ForEach-Object { $_.Line }; throw "Live fixture didn't compile. See $log" }
if (Test-Path -LiteralPath "$Fixture/live-report.txt") { Get-Content "$Fixture/live-report.txt" }
if (!$Holder) { Copy-Item -LiteralPath "$Fixture/live-trace.txt" -Destination (Join-Path $PSScriptRoot 'live-trace.txt') -Force -ErrorAction SilentlyContinue }
$count = if (Test-Path -LiteralPath "$Fixture/live-frames.txt") { [int](Get-Content "$Fixture/live-frames.txt") } else { 0 }
if ($count -gt 0 -and !$Holder) {
    $videos = Join-Path $PSScriptRoot 'Videos'
    New-Item -ItemType Directory -Force -Path $videos | Out-Null
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/LiveFrames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 20 "$videos/VehiclesLive.mp4"
}
if (!(Select-String -LiteralPath $log -SimpleMatch 'Vehicles live fixture passed' -Quiet)) { throw "Vehicles live fixture failed. See $log" }
Write-Output 'PASS'
