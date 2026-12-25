# Renders HEV movement's gmod player animations on the real gorilla. Needs Tests/HLVRWeaponsLive/Run.ps1 to have built its project once.
# -ThirdPerson films the video through HEVThirdPerson's camera.
# -Only rules checks reloading, the fists and the weapon menu, no animation.
# -Model re-bakes Garry's Mod's player model and copies the finished assets into the Unity project.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Base = (Join-Path $env:TEMP 'GPhysHLVRWeaponsLive'),
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysPlayerAnims'),
    [ValidateSet('', 'move', 'guns', 'fists', 'rules', 'hold')][string]$Only = '',
    # just this one, for -Only guns.
    [string]$Gun = '',
    [switch]$Model,
    [switch]$ThirdPerson
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (!(Test-Path $Fixture)) { Copy-Item -Recurse $Base $Fixture }
$live = Join-Path $Fixture 'Assets/LiveScripts'
$types = "$repo/GPhys/Types"
Copy-Item ("GPhysHoldable", "HLVRWeaponBase", "HLVRReload", "ShellCasing", "Pistol", "Shotgun", "SMG", "AR2", "Revolver", "Crossbow", "RocketLauncher", "SniperRifle", "SniperRound", "WeaponScope", "Crowbar", "Fists" | ForEach-Object { "$types/Objects/$_.cs" }) $live -Force
Copy-Item "$types/HL2FXLibrary.cs", "$types/HandPoser.cs", "$types/VelocityTracker.cs", "$types/WeaponSelection.cs", "$types/DesktopHud.cs", "$types/QuickInfo.cs", "$types/WeaponSelectPack.cs", "$types/Studio/StudioAnimLibrary.cs", "$types/Studio/StudioPose.cs",
    "$types/PlayerAnims/GModPlayerAnimState.cs", "$types/PlayerAnims/GModGorillaRetarget.cs", "$types/PlayerAnims/GModHold.cs", "$types/PlayerAnims/GModFistsView.cs", "$types/PlayerAnims/ThirdPersonView.cs", "$repo/Tests/HLVRWeaponsLive/HLVRWeaponsLiveStubs.cs" $live -Force
. "$repo/Tests/HLVRWeaponsLive/CopyRpgLaser.ps1" "$types/Objects" $live
$sprites = 'Assets/BundledAssets/GPhys/Icons/sprites'
New-Item -ItemType Directory -Force "$Fixture/$sprites" | Out-Null
Copy-Item "$UnityProject/$sprites/rocketlaser.png*", "$UnityProject/$sprites/redglow1.png*" "$Fixture/$sprites" -Force
Copy-Item "$PSScriptRoot/PlayerAnimsStubs.cs" $live -Force
Remove-Item "$Fixture/Assets/Editor/HLVRWeaponsLiveFixture.cs*", "$Fixture/Assets/Editor/HoldTuner.cs*", "$Fixture/Assets/Editor/SniperScene.cs*", "$Fixture/Assets/Editor/ImportRifle.cs*" -ErrorAction SilentlyContinue
Copy-Item "$PSScriptRoot/PlayerAnimsFixture.cs", "$UnityProject/Assets/Editor/HL2ModelImporter.cs" "$Fixture/Assets/Editor" -Force
Copy-Item "$types/HudWeaponSelection.cs" "$Fixture/loadout.txt" -Force
Copy-Item "$repo/GPhys/Animations/gmod_player_anims.bin", "$repo/GPhys/Hud/weapon_select.bin" $Fixture -Force

function Invoke-Unity([string]$method, [string]$log) {
    $p = Start-Process $Unity -WindowStyle Hidden -PassThru -ArgumentList '-batchmode', '-force-d3d11', '-projectPath', "`"$Fixture`"", '-executeMethod', "PlayerAnimsFixture.$method", '-logFile', "`"$Fixture/$log`""
    Wait-Process -InputObject $p -Timeout 240 -ErrorAction SilentlyContinue
    if (!$p.HasExited) { Stop-Process -Id $p.Id -Force; throw "$method timed out" }
    $bad = Select-String "$Fixture/$log" -Pattern '^Assets.*error CS\d+' | Select-Object -First 12 -Unique
    if ($bad) { $bad | ForEach-Object Line; throw 'the fixture did not compile' }
}

$g = 'Assets/BundledAssets/GPhys'
if ($Model) {
    $out = Join-Path $Fixture 'ModelBake'
    & python -I "$repo/Tools/GModPlayer/bake_player_model.py" $out
    if ($LASTEXITCODE) { throw 'model bake failed' }
    Copy-Item "$out/kleiner.json" $Fixture -Force
    foreach ($kind in 'Materials', 'Animations') {
        New-Item -ItemType Directory -Force "$Fixture/$g/$kind/GModPlayer" | Out-Null
        Copy-Item "$out/$kind/*" "$Fixture/$g/$kind/GModPlayer" -Force
    }
    foreach ($a in & python -I "$repo/Tests/Walkers/collect_deps.py" $UnityProject 'BundledAssets/GPhys/Models/hunter/ministrider_shader.mat' 'BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl') {
        New-Item -ItemType Directory -Force (Split-Path "$Fixture/$a") | Out-Null
        Copy-Item "$UnityProject/$a", "$UnityProject/$a.meta" (Split-Path "$Fixture/$a") -Force
    }
    Invoke-Unity 'ImportModel' 'model.log'
    if (!(Test-Path "$Fixture/$g/Prefabs/GModPlayer_P.prefab")) { throw 'the import made no prefab, see model.log' }
    Select-String "$Fixture/model.log" -SimpleMatch '[HL2ModelImporter]' | Select-Object -First 1 | ForEach-Object Line
}
elseif (!(Test-Path "$Fixture/$g/Prefabs/GModPlayer_P.prefab")) {
    foreach ($a in & python -I "$repo/Tests/Walkers/collect_deps.py" $UnityProject 'BundledAssets/GPhys/Prefabs/GModPlayer_P.prefab') {
        New-Item -ItemType Directory -Force (Split-Path "$Fixture/$a") | Out-Null
        Copy-Item "$UnityProject/$a", "$UnityProject/$a.meta" (Split-Path "$Fixture/$a") -Force
    }
}
$env:GPHYS_ONLY = $Only
$env:GPHYS_GUN = $Gun
$env:GPHYS_VIEW = if ($ThirdPerson) { 'third' } else { '' }
$suffix = $Only + $Gun + $(if ($ThirdPerson) { 'Third' })
Remove-Item "$Fixture/anims-report.txt" -ErrorAction SilentlyContinue
Invoke-Unity 'Run' 'anims.log'
Get-Content "$Fixture/anims-report.txt"
$n = [int](Get-Content "$Fixture/anims-frames.txt")
if ($n) {
    New-Item -ItemType Directory -Force "$PSScriptRoot/Videos" | Out-Null
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/AnimFrames/f%05d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 20 "$PSScriptRoot/Videos/PlayerAnims$suffix.mp4"
}
if ($Model -and !(Select-String "$Fixture/anims-report.txt" -Pattern '^FAIL')) {
    foreach ($path in 'Models/GModPlayer', 'Materials/GModPlayer', 'Animations/GModPlayer', 'Prefabs/GModPlayer_P.prefab') {
        $to = "$UnityProject/$g/$path"
        if (Test-Path "$Fixture/$g/$path" -PathType Container) {
            New-Item -ItemType Directory -Force $to | Out-Null
            Copy-Item "$Fixture/$g/$path/*" $to -Recurse -Force
        }
        else { Copy-Item "$Fixture/$g/$path" $to -Force }
        Copy-Item "$Fixture/$g/$path.meta" "$to.meta" -Force
    }
    'copied the player model into the unity project'
}
