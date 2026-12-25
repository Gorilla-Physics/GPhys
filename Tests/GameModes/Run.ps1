param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysGameModeTest-$([Guid]::NewGuid().ToString('N'))"),
    [string]$Captures = (Join-Path $ProjectPath 'Captures')
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }
$project = (New-Item -ItemType Directory -Path $ProjectPath).FullName
New-Item -ItemType Directory -Path "$project/Assets/GameModeFixture", "$project/Packages", "$project/ProjectSettings" | Out-Null

$ugui = Get-ChildItem "$UnityProject/Library/PackageCache" -Directory -Filter 'com.unity.ugui@*' | Select-Object -First 1
if (-not $ugui) { throw 'The Unity project has no cached uGUI package.' }
@{ dependencies = @{
    'com.unity.ugui' = 'file:' + $ugui.FullName.Replace('\', '/')
    'com.unity.modules.ui' = '1.0.0'
    'com.unity.modules.imgui' = '1.0.0'
    'com.unity.modules.imageconversion' = '1.0.0'
    'com.unity.modules.physics' = '1.0.0'
    'com.unity.modules.ai' = '1.0.0'
    'com.unity.modules.assetbundle' = '1.0.0'
    'com.unity.modules.animation' = '1.0.0'
    'com.unity.modules.jsonserialize' = '1.0.0'
} } | ConvertTo-Json | Set-Content -LiteralPath "$project/Packages/manifest.json"
Copy-Item -LiteralPath "$UnityProject/ProjectSettings/ProjectVersion.txt" -Destination "$project/ProjectSettings"
Copy-Item -LiteralPath "$UnityProject/Assets/TextMesh Pro" -Destination "$project/Assets" -Recurse

$gphys = 'BundledAssets/GPhys'
$assets = @(
    "$gphys/Prefabs/SpawnMenu_P.prefab", "$gphys/Icons/4000_1269.jpg", "$gphys/Icons/gorillatexture.png",
    "$gphys/Icons/spawn/square.png", "$gphys/Models/betterpitdrone/pit_drone_01.bmp"
)
foreach ($icon in 'money_pound', 'page_gear', 'music', 'monkey', 'application_view_tile', 'world_add', 'map', 'controller', 'flag_red') {
    $assets += "$gphys/Icons/spawn/materials/icon16/$icon.png"
}
foreach ($asset in $assets) {
    $parent = Split-Path -Parent "$project/Assets/$asset"
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath "$UnityProject/Assets/$asset", "$UnityProject/Assets/$asset.meta" -Destination $parent
}
New-Item -ItemType Directory -Path "$project/Assets/$gphys/Fonts", $Captures -Force | Out-Null
Get-ChildItem -LiteralPath "$UnityProject/Assets/$gphys/Fonts" -File | Copy-Item -Destination "$project/Assets/$gphys/Fonts"

Copy-Item -LiteralPath "$repo/GPhys/Types/SpawnMenuGameModePage.cs", "$repo/GPhys/Abstracts/CGPhysGameMode.cs",
    "$repo/GPhys/Types/GameModes/GameModeManager.cs", "$repo/GPhys/Types/GameModes/CaptureTheFlag.cs",
    "$repo/GPhys/Types/GameModes/CaptureTheFlagArena.cs", "$repo/GPhys/PhysNetwork/PhysNetworking.GameModes.cs",
    "$repo/GPhys/PhysNetwork/PhysNetworking.Possession.cs", "$repo/GPhys/PhysNetwork/NetworkedObject.cs",
    "$repo/GPhys/Types/RemotePossessionView.cs", "$repo/GPhys/Types/NpcPossessionRig.cs", "$repo/GPhys/Types/NpcPossessionViews.cs",
    "$repo/GPhys/Types/Networking/WeaponNetworkMessage.cs",
    "$PSScriptRoot/GameModeRegression.cs", "$PSScriptRoot/GameModeTestBindings.cs", "$PSScriptRoot/MonsterNetworkRegression.cs", "$PSScriptRoot/MonsterFivePlayerVideo.cs" -Destination "$project/Assets/GameModeFixture"
& (Join-Path $repo 'Tests/SourceSlice/Slice.ps1') -Source "$repo/GPhys/Types/GameModes/BeTheMonster.cs" -Destination "$project/Assets/GameModeFixture" `
    -Keep BeTheMonster, MonsterArena, MonsterFacilityArena, MonsterMeatCavesArena, MonsterBackroomsArena, MonsterArenaDressing, MonsterArenaRigLighting, MapStage, MapFinish, LightKind, LightMotion, MapLight, MonsterMap, MonsterMapData, MonsterMapLights, MonsterMapAmbient, MonsterMapGlows, MonsterMapPropSync, MonsterMapTextures, AmbientGrid, MonsterMapBaker, MonsterMapFacility, MonsterMapMeatCaves, MonsterMapBackrooms
Set-Content "$project/bundle-path.txt" (Join-Path $UnityProject 'Assets/StreamingAssets/gphys')
$log = "$project/game-modes.log"
$result = "$project/game-mode-result.txt"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $project),
    '-executeMethod', 'GameModeRegression.Run', '-logFile', ('"{0}"' -f $log),
    '-settingsCaptures', ('"{0}"' -f $Captures), '-job-worker-count', '2'
) -WindowStyle Hidden -PassThru
Write-Output "Game mode test project $project"
Wait-Process -InputObject $editor -Timeout 300
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Write-Output 'Game mode, protocol, arena and spawn-menu checks passed.'
Write-Output "Captures in $Captures"

$video = Join-Path $Captures 'be-the-monster-network.mp4'
Push-Location $Captures
try {
    @'
1
00:00:00,000 --> 00:00:02,500
Monster client (left) | Survivor client (right)
Loopback packet fixture
'@ | Set-Content 'monster-captions.srt' -Encoding utf8
    ffmpeg -hide_banner -loglevel error -y -framerate 12 -i 'monster-host-%03d.png' -framerate 12 -i 'monster-guest-%03d.png' -filter_complex '[0:v][1:v]hstack,subtitles=monster-captions.srt,format=yuv420p[v]' -map '[v]' -c:v libx264 -movflags +faststart $video
    if ($LASTEXITCODE -ne 0) { throw 'Be The Monster video export failed.' }
} finally { Pop-Location }
Write-Output $video

$matchVideo = Join-Path $Captures 'pitdrone-five-player-match.mp4'
Push-Location $Captures
try {
    @'
1
00:00:00,000 --> 00:00:03,570
BE THE MONSTER  |  FREIGHT YARD
Five simulated players: Pit Drone vs. four survivors

2
00:00:03,583 --> 00:00:05,322
Three survivors remain

3
00:00:05,333 --> 00:00:07,072
Two survivors remain

4
00:00:07,083 --> 00:00:08,822
One survivor remains

5
00:00:08,833 --> 00:00:12,167
PIT DRONE WINS
4 of 4 survivors eliminated
'@ | Set-Content 'pitdrone-match.srt' -Encoding utf8
    ffmpeg -hide_banner -loglevel error -y -framerate 12 -i 'pitdrone-match-%03d.png' -vf 'subtitles=pitdrone-match.srt:force_style=FontSize=18,format=yuv420p' -c:v libx264 -movflags +faststart $matchVideo
    if ($LASTEXITCODE -ne 0) { throw 'Five-player Pit Drone video export failed.' }
} finally { Pop-Location }
Write-Output $matchVideo
