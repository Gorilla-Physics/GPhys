param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysHLVRWeaponsLive'),
    [switch]$Tune,
    # the folder Tests/SniperRifle/model_rifle.py wrote. builds the rifle's prefab from it and only checks that gun.
    [string]$Rifle
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$g = 'Assets/BundledAssets/GPhys'
foreach ($d in 'Assets/Editor', 'Assets/LiveScripts', 'ProjectSettings', 'Packages') { New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $d) | Out-Null }
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset', 'NavMeshAreas.asset', 'DynamicsManager.asset', 'TimeManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$assets = & python -I (Join-Path $PSScriptRoot '../Walkers/collect_deps.py') $UnityProject 'BundledAssets/GPhys/Prefabs/Pistol_P.prefab' 'BundledAssets/GPhys/Prefabs/SMG_P.prefab' 'BundledAssets/GPhys/Prefabs/AR2_P.prefab' 'BundledAssets/GPhys/Prefabs/Shotgun_P.prefab' 'BundledAssets/GPhys/Prefabs/Revolver_P.prefab' 'BundledAssets/GPhys/Prefabs/Crossbow_P.prefab' 'BundledAssets/GPhys/Prefabs/RocketLauncher_P.prefab' 'BundledAssets/GPhys/Prefabs/RocketProjectile_P.prefab' 'BundledAssets/GPhys/Prefabs/Crowbar_P.prefab' 'BundledAssets/GPhys/Prefabs/ToolGun_P.prefab' 'BundledAssets/GPhys/Prefabs/HL2FX.prefab' 'BundledAssets/GPhys/Prefabs/GravGun_P.prefab' 'BundledAssets/GPhys/Icons/sprites/rocketlaser.png' 'BundledAssets/GPhys/Icons/effects/bluelaser1.png' 'BundledAssets/GPhys/Icons/sprites/redglow1.png' 'GorillaTag/Prefabs/Gorilla Player Networked.prefab' `
    'BundledAssets/GPhys/Renderer/URP-HighFidelity.asset' 'Settings/URP-Balanced.asset' 'Settings/URP-Performant.asset'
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
Copy-Item "$repo/GPhys/Types/Objects/GPhysHoldable.cs","$repo/GPhys/Types/Objects/HLVRWeaponBase.cs","$repo/GPhys/Types/Objects/HLVRReload.cs","$repo/GPhys/Types/Objects/ShellCasing.cs","$repo/GPhys/Types/Objects/Pistol.cs","$repo/GPhys/Types/Objects/Shotgun.cs","$repo/GPhys/Types/Objects/SMG.cs","$repo/GPhys/Types/Objects/AR2.cs","$repo/GPhys/Types/Objects/Revolver.cs","$repo/GPhys/Types/Objects/Crossbow.cs","$repo/GPhys/Types/Objects/SniperRifle.cs","$repo/GPhys/Types/Objects/SniperRound.cs","$repo/GPhys/Types/Objects/WeaponScope.cs","$repo/GPhys/Types/Objects/RocketLauncher.cs","$repo/GPhys/Types/Objects/Crowbar.cs", "$repo/GPhys/Types/HL2FXLibrary.cs", "$repo/GPhys/Types/HandPoser.cs", "$repo/GPhys/Types/VelocityTracker.cs", "$PSScriptRoot/HLVRWeaponsLiveStubs.cs" -Destination $live -Force
. "$PSScriptRoot/CopyRpgLaser.ps1" "$repo/GPhys/Types/Objects" $live
Copy-Item "$PSScriptRoot/HLVRWeaponsLiveFixture.cs", "$PSScriptRoot/HoldTuner.cs", "$PSScriptRoot/SniperScene.cs", "$repo/Tests/SniperRifle/ImportRifle.cs" -Destination "$Fixture/Assets/Editor" -Force
$rifleAssets = 'Prefabs/SniperRifle_P.prefab', 'Models/SniperRifle', 'Materials/SniperRifle'
$method = 'HLVRWeaponsLiveFixture.Run'
if ($Rifle) {
    $env:GPHYS_ONLY = 'sniper'
    $env:GPHYS_RIFLE = (Resolve-Path -LiteralPath $Rifle).Path
    $method = 'ImportRifle.BuildThenRun'
}
if (!$Rifle -or !(Test-Path -LiteralPath (Join-Path $Fixture "$g/Prefabs/SniperRifle_P.prefab"))) {
    foreach ($item in $rifleAssets) {
        foreach ($end in '', '.meta') {
            $source = Join-Path $UnityProject "$g/$item$end"
            if (!(Test-Path -LiteralPath $source)) { continue }
            $into = Split-Path (Join-Path $Fixture "$g/$item")
            New-Item -ItemType Directory -Force -Path $into | Out-Null
            Copy-Item -LiteralPath $source -Destination $into -Recurse -Force
        }
    }
}
if ($Tune) {
    $tuning = Join-Path $PSScriptRoot 'HoldTuning.txt'
    Start-Process -FilePath $Unity -ArgumentList @('-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', 'HLVRWeaponsLiveFixture.Tune',
        '-holdTuning', ('"{0}"' -f $tuning), '-logFile', ('"{0}"' -f (Join-Path $Fixture 'tuner.log'))) | Out-Null
    Write-Output "Hold tuner opening; it saves to $tuning"
    return
}
$log = Join-Path $Fixture 'weapons-live.log'
foreach ($f in 'live-report.txt', 'live-frames.txt', 'live-trace.txt') { Remove-Item -LiteralPath (Join-Path $Fixture $f) -ErrorAction SilentlyContinue }
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', $method, '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 900 -ErrorAction SilentlyContinue
if (!$process.HasExited) { Stop-Process -Id $process.Id -Force }
$compile = Select-String -LiteralPath $log -Pattern 'error CS\d+' | Select-Object -First 10
if ($compile) { $compile | ForEach-Object { $_.Line }; throw "Live fixture didn't compile. See $log" }
if (Test-Path -LiteralPath "$Fixture/live-report.txt") { Get-Content "$Fixture/live-report.txt" }
Copy-Item -LiteralPath "$Fixture/live-trace.txt" -Destination (Join-Path $PSScriptRoot 'live-trace.txt') -Force -ErrorAction SilentlyContinue
$count = if (Test-Path -LiteralPath "$Fixture/live-frames.txt") { [int](Get-Content "$Fixture/live-frames.txt") } else { 0 }
if ($count -gt 0) {
    $videos = Join-Path $PSScriptRoot 'Videos'
    New-Item -ItemType Directory -Force -Path $videos | Out-Null
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/LiveFrames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 20 "$videos/HLVRWeaponsLive.mp4"
}
if (!(Select-String -LiteralPath $log -SimpleMatch 'HLVR weapons live fixture passed' -Quiet)) { throw "HLVR weapons live fixture failed. See $log" }
Write-Output 'PASS'
