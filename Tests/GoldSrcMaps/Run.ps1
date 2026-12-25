param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ('GPhysGoldSrc-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))),
    [switch]$BuildShader,
    [switch]$Stereo,
    [switch]$NpcVisuals,
    [switch]$Assassins,
    [switch]$RetroHeadcrab,
    [switch]$RetroBullsquid,
    [switch]$RetroHoundeye,
    [switch]$RetroZombie,
    [switch]$RetroApache,
    [switch]$RetroOsprey,
    [switch]$RetroTargeting,
    [switch]$Roach,
    [switch]$SourceMaps,
    [switch]$SourceOtherGames,
    [switch]$SourcePortal,
    [switch]$SourceStation,
    [switch]$SourceEntities,
    [string]$SourceGame = 'C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2',
    [switch]$SourceVideo,
    [switch]$PortalTraversal,
    [switch]$BuildSourceHdrShader,
    [switch]$RetroFlock,
    [switch]$RetroBarnacle,
    [switch]$BarnacleNpcAnimations,
    [switch]$RetroISlave,
    [switch]$PitDrone,
    [switch]$Voltigore,
    [switch]$Shockroach,
    [switch]$ShockTrooper,
    [switch]$Pitworm,
    [switch]$Geneworm,
    [switch]$Video,
    [switch]$CampaignAudit,
    [switch]$MapMechanics,
    [switch]$Citizen,
    [switch]$SourceArrival,
    [switch]$BarneyCalhoun,
    [switch]$Monk,
    [switch]$Crow,
    [switch]$AlyxVance,
    [switch]$StoryNpc,
    [switch]$SourceIntro,
    [switch]$Odessa,
    [switch]$Vortigaunt,
    [switch]$Metropolice,
    [switch]$CombineSoldier,
    [switch]$Headcrab,
    [switch]$Gonarch,
    [switch]$CompileOnly,
    [string]$HeadcrabOnly,
    # just the room checks, on one map.
    [string]$OnlyMap
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$graph = 'Assets/BundledAssets/GPhys/Shaders/GoldSrc BSP.shadergraph'
$renderer = 'Assets/BundledAssets/GPhys/Renderer'
$editor = Join-Path $Fixture 'Assets/Editor'
$runtime = Join-Path $Fixture 'Assets/FixtureRuntime'
$shaderBundle = Join-Path $repo 'GPhys/Shaders/gphys-goldsrc-bsp'
$loadingBundle = Join-Path $UnityProject 'Assets/StreamingAssets/gphys_loading'
$output = Join-Path $Fixture 'GoldSrcOutput'
$packages = Join-Path $Fixture 'Packages'
$settings = Join-Path $Fixture 'ProjectSettings'

foreach ($directory in @($editor, $runtime, $settings, $packages, $output, (Join-Path $Fixture $renderer),
        (Join-Path $Fixture 'Assets/Settings'), (Split-Path (Join-Path $Fixture $graph)))) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}
Copy-Item -LiteralPath (Join-Path $UnityProject $graph),(Join-Path $UnityProject "$graph.meta") -Destination (Split-Path (Join-Path $Fixture $graph))
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/GoldSrcSkyBrush.shader') -Destination (
    Join-Path (Split-Path (Join-Path $Fixture $graph)) 'GoldSrc Sky Brush.shader')
Copy-Item -Path (Join-Path $UnityProject "$renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture $renderer)
Copy-Item -Path (Join-Path $UnityProject 'Assets/Settings/*') -Destination (Join-Path $Fixture 'Assets/Settings')
Copy-Item -LiteralPath (Join-Path $UnityProject 'ProjectSettings/ProjectVersion.txt'),(Join-Path $UnityProject 'ProjectSettings/ProjectSettings.asset'),(Join-Path $UnityProject 'ProjectSettings/GraphicsSettings.asset'),(Join-Path $UnityProject 'ProjectSettings/NavMeshAreas.asset') -Destination $settings
Copy-Item -Path (Join-Path $repo 'GPhys/Types/Maps/GoldSrc/*.cs') -Exclude 'GameBindings.cs' -Destination $runtime
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'FixtureGame.cs'),(Join-Path $repo 'GPhys/Types/PathFinder.RuntimeMap.cs'),
    (Join-Path $repo 'GPhys/Types/Maps/MapItem.cs'),(Join-Path $repo 'GPhys/Types/Maps/MapManager.Catalog.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/Ragdoll.cs') -Destination $runtime
$bullchicken = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Bullchicken.cs') -Raw
('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $bullchicken) |
    Set-Content -LiteralPath (Join-Path $runtime 'Bullchicken.cs')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GoldSrcMapRegression.cs'),(Join-Path $PSScriptRoot 'GoldSrcCampaignVideo.cs'),
    (Join-Path $PSScriptRoot 'GoldSrcStereoRegression.cs') -Destination $editor
foreach ($name in 'RetroHeadcrab', 'RetroHoundeye', 'RetroZombie', 'RetroApache', 'RetroBullsquid', 'RetroBullsquidSpit', 'TalkMonster', 'RetroFlockingFlyer', 'RetroBarnacle', 'RetroISlave', 'RetroOsprey', 'RetroPlayerTargets') {
    $retroSource = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$name.cs") -Raw
    $retroSource.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
}
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Beam.cs'),(Join-Path $repo 'GPhys/Types/Studio/SoundEmitters.cs') -Destination $runtime
$roachSource = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Insect/Roach.cs') -Raw
$roachSource | Set-Content -LiteralPath (Join-Path $runtime 'Roach.cs')
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/DecalMeshData.cs'),(Join-Path $repo 'GPhys/Types/DecalProjection.cs') -Destination $runtime

$dependencies = [ordered]@{}
foreach ($name in @('ai', 'assetbundle', 'imageconversion', 'physics', 'vehicles', 'animation', 'ui', 'uielements', 'imgui', 'terrain',
        'terrainphysics', 'jsonserialize', 'particlesystem', 'director', 'audio', 'unitywebrequest', 'unitywebrequestaudio',
        'subsystems', 'xr')) {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in @('ai.navigation', 'ugui', 'burst', 'collections', 'inputsystem', 'mathematics', 'render-pipelines.core',
        'render-pipelines.universal-config', 'render-pipelines.universal', 'rendering.light-transport',
        'searcher', 'shadergraph', 'test-framework.performance', 'xr.core-utils', 'xr.legacyinputhelpers',
        'xr.management', 'xr.mock-hmd', 'animation.rigging')) {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" |
        Select-Object -First 1
    if (!$package) { throw "Unity package com.unity.$name is not cached in $UnityProject." }
    $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $packages 'manifest.json')

# FixtureGame and Ragdoll name these whatever is being run, so every run needs them from somewhere.
function Add-SharedSources {
    foreach ($folder in 'Choreo', 'Studio') {
        foreach ($file in Get-ChildItem (Join-Path $repo "GPhys/Types/$folder/*.cs")) {
            if (!(Test-Path -LiteralPath (Join-Path $runtime $file.Name))) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
        }
    }
    # the source runs have their own stand-ins.
    if (Test-Path -LiteralPath (Join-Path $runtime 'SourceMapVideoStubs.cs')) { return }
    if (!(Test-Path -LiteralPath (Join-Path $runtime 'Squad.cs'))) { Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime }
    if (!(Test-Path -LiteralPath (Join-Path $runtime 'Citizen.cs'))) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'NoCitizens.cs') -Destination $runtime }
}

function Invoke-Unity([string]$Method, [string]$Log, [string[]]$Options) {
    Add-SharedSources
    $arguments = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', $Method,
        '-logFile', ('"{0}"' -f $Log)) + @($Options | Where-Object { $_ })
    if ($SourceArrival) { $arguments += '-gphysSourceArrival' }
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
    Wait-Process -InputObject $process -Timeout $(if ($SourceVideo -or $Citizen -or $BarneyCalhoun -or $Monk -or $Crow -or $AlyxVance -or $StoryNpc -or $Odessa -or $Metropolice -or $CombineSoldier -or $Vortigaunt -or $Headcrab -or $Gonarch) { 2400 } elseif ($CampaignAudit) { 720 } else { 900 })
    if ($process.ExitCode -ne 0) { throw "Unity exited with code $($process.ExitCode). See $Log." }
}

if ($Citizen -or $StoryNpc -or $Crow -or $BarneyCalhoun -or $AlyxVance -or $Odessa -or $Monk -or $Vortigaunt -or $CombineSoldier -or $Metropolice -or $Headcrab -or $Gonarch) {
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Maps/Source/SourceScriptBody.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'NoNodeWalk.cs') -Destination $runtime
}
if ($Citizen -or $StoryNpc -or $SourceIntro) {
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceArrivalFixture.cs') -Destination $editor
}
if ($StoryNpc -or $SourceIntro -or $Vortigaunt) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'NpcVoiceClip.cs') -Destination $editor
}
if ($Monk -or $Vortigaunt -or $StoryNpc -or $SourceIntro -or $Crow) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'NpcClip.cs') -Destination $editor
}

function Export-NpcClips($Name, $OutputDir, $Clips) {
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    $dest = Join-Path $repo "Tests/$Name"
    $videos = Join-Path $dest 'Videos'
    $shots = Join-Path $dest 'Screenshots'
    New-Item -ItemType Directory -Path $videos, $shots -Force | Out-Null
    foreach ($clip in $Clips) {
        $frames = Join-Path $OutputDir "$clip/frames/%04d.jpg"
        $mp4 = Join-Path $videos "$clip.mp4"
        $audio = @()
        if ($clip -eq 'lipsync' -or $clip -like 'voice-*') {
            $audio = @('-i', (Join-Path $OutputDir "$clip/voice.wav"), '-c:a', 'aac', '-b:a', '160k')
        }
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i $frames @audio -c:v libx264 -preset fast -crf 16 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export $Name $clip." }
        Write-Output $mp4
    }
    Copy-Item -Path (Join-Path $OutputDir 'Screenshots/*.png') -Destination $shots -Force
}

if ($Citizen) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Citizen/CitizenAssets.cs'),
        (Join-Path $repo 'Tests/Citizen/CitizenFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/Citizen/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the citizen assets.' }
    if (!$SourceArrival) {
        $prefabs = 'Strider_P', 'Gunship_P', 'RocketProjectile_P' | ForEach-Object { "BundledAssets/GPhys/Prefabs/$_.prefab" }
        $rpgDeps = & python -I (Join-Path $repo 'Tests/Walkers/collect_deps.py') $UnityProject @prefabs
        if ($LASTEXITCODE -ne 0) { throw 'Could not collect the RPG prefab dependencies.' }
        foreach ($relative in $rpgDeps) {
            $source = Join-Path $UnityProject $relative
            if (!(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
            $destination = Join-Path $Fixture $relative
            New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
            Copy-Item -LiteralPath $source -Destination $destination -Force
            if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" -Force }
        }
    }
    $citizenOutput = Join-Path $Fixture 'CitizenOutput'
    New-Item -ItemType Directory -Path $citizenOutput -Force | Out-Null
    Invoke-Unity 'CitizenFixture.Begin' (Join-Path $Fixture 'citizen.log') @()
    if ((Get-Content -LiteralPath (Join-Path $citizenOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Citizen fixture failed. See $Fixture\citizen.log."
    }
    if ($SourceArrival) { Get-Content -LiteralPath (Join-Path $citizenOutput 'result.txt'); return }
    $videos = Join-Path $repo 'Tests/Citizen/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $citizenOutput 'flex_report.txt') -Destination (Join-Path $videos 'flex_report.txt') -Force
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('gallery', 'lipsync', 'lookat', 'scene', 'chatter', 'locomotion', 'combat', 'rpg-moving', 'rpg-gunship', 'rpg-gunship-squad', 'squad', 'death')) {
        $frames = Join-Path (Join-Path $citizenOutput $clip) 'frames/%04d.jpg'
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i $frames -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export $clip." }
        Write-Output $mp4
    }
    Write-Output $videos
    return
}

if ($BarneyCalhoun) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/BarneyCalhoun.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'BarneyCalhoun.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/BarneyCalhoun/BarneyCalhounFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/BarneyCalhoun/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the barney assets.' }
    $barneyOutput = Join-Path $Fixture 'BarneyCalhounOutput'
    New-Item -ItemType Directory -Path $barneyOutput -Force | Out-Null
    Invoke-Unity 'BarneyCalhounFixture.Begin' (Join-Path $Fixture 'barney.log') @()
    if ((Get-Content -LiteralPath (Join-Path $barneyOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Barney Calhoun fixture failed. See $Fixture\barney.log."
    }
    Get-Content -LiteralPath (Join-Path $barneyOutput 'result.txt')
    $videos = Join-Path $repo 'Tests/BarneyCalhoun/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('gallery', 'lipsync', 'squad', 'combat', 'death')) {
        $framesDir = Join-Path (Join-Path $barneyOutput $clip) 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export barney $clip." }
        Write-Output $mp4
    }
    $shots = Join-Path $barneyOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/BarneyCalhoun/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

if ($Monk) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Monk.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'Monk.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Monk/MonkFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/Monk/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Monk assets.' }
    $monkOutput = Join-Path $Fixture 'MonkOutput'
    New-Item -ItemType Directory -Path $monkOutput -Force | Out-Null
    Invoke-Unity 'MonkFixture.Begin' (Join-Path $Fixture 'monk.log') @()
    if ((Get-Content -LiteralPath (Join-Path $monkOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Monk fixture failed. See $Fixture\monk.log."
    }
    Get-Content -LiteralPath (Join-Path $monkOutput 'result.txt')
    Export-NpcClips 'Monk' $monkOutput @('gallery', 'lipsync', 'patrol', 'combat')
    return
}


if ($Crow) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    foreach ($bird in 'Crow', 'Pigeon', 'Seagull') {
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$bird.cs") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$bird.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Crow/CrowFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/Crow/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Crow assets.' }
    $crowOutput = Join-Path $Fixture 'CrowOutput'
    New-Item -ItemType Directory -Path $crowOutput -Force | Out-Null
    Invoke-Unity 'CrowFixture.Begin' (Join-Path $Fixture 'crow.log') @()
    if ((Get-Content -LiteralPath (Join-Path $crowOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Crow fixture failed. See $Fixture\crow.log."
    }
    Get-Content -LiteralPath (Join-Path $crowOutput 'result.txt')
    Export-NpcClips 'Crow' $crowOutput @('gallery', 'flight', 'wall', 'gunshot', 'death', 'hop', 'pigeon-gallery', 'pigeon-flight', 'seagull-gallery', 'seagull-flight')
    return
}

if ($AlyxVance) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/AlyxVance.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'AlyxVance.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Alyx/AlyxVanceFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Alyx/AlyxVanceStubs.cs') -Destination $runtime
    & python (Join-Path $repo 'Tests/Alyx/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the alyx assets.' }
    $alyxOutput = Join-Path $Fixture 'AlyxVanceOutput'
    New-Item -ItemType Directory -Path $alyxOutput -Force | Out-Null
    Invoke-Unity 'AlyxVanceFixture.Begin' (Join-Path $Fixture 'alyx.log') @()
    if ((Get-Content -LiteralPath (Join-Path $alyxOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Alyx Vance fixture failed. See $Fixture\alyx.log."
    }
    Get-Content -LiteralPath (Join-Path $alyxOutput 'result.txt')
    $videos = Join-Path $repo 'Tests/Alyx/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('gallery', 'emptool', 'footik', 'lipsync', 'squad', 'pistol', 'death')) {
        $framesDir = Join-Path (Join-Path $alyxOutput $clip) 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export alyx $clip." }
        Write-Output $mp4
    }
    $shots = Join-Path $alyxOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/Alyx/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

if ($StoryNpc -or $SourceIntro) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    foreach ($name in 'StoryNpc', 'EliVance', 'IsaacKleiner', 'JudithMossman', 'WallaceBreen', 'GMan', 'ArneMagnusson') {
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$name.cs") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/StoryNPCs/StoryNpcFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/StoryNPCs/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the story NPC assets.' }
}

if ($StoryNpc) {
    $storyOutput = Join-Path $Fixture 'StoryNpcOutput'
    New-Item -ItemType Directory -Path $storyOutput -Force | Out-Null
    Invoke-Unity 'StoryNpcFixture.Begin' (Join-Path $Fixture 'story_npc.log') @()
    if ((Get-Content -LiteralPath (Join-Path $storyOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Story NPC fixture failed. See $Fixture\story_npc.log."
    }
    Get-Content -LiteralPath (Join-Path $storyOutput 'result.txt')
    if ($SourceArrival) { Get-Content -LiteralPath (Join-Path $storyOutput 'result.txt'); return }
    Export-NpcClips 'StoryNPCs' $storyOutput @('voice-eli','voice-kleiner','voice-mossman','voice-breen','voice-gman','voice-magnusson')
    $videos = Join-Path $repo 'Tests/StoryNPCs/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('gallery', 'choreo', 'lookat', 'invulnerable', 'gman')) {
        $framesDir = Join-Path (Join-Path $storyOutput $clip) 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export story $clip." }
        Write-Output $mp4
    }
    $shots = Join-Path $storyOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/StoryNPCs/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

if ($Odessa) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/OdessaCubbage.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'OdessaCubbage.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Odessa/OdessaFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/Odessa/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Odessa assets.' }
    $odessaOutput = Join-Path $Fixture 'OdessaOutput'
    New-Item -ItemType Directory -Path $odessaOutput -Force | Out-Null
    Invoke-Unity 'OdessaFixture.Begin' (Join-Path $Fixture 'odessa.log') @()
    if ((Get-Content -LiteralPath (Join-Path $odessaOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(
?
|$)') {
        throw "Odessa fixture failed. See $Fixture\odessa.log."
    }
    Get-Content -LiteralPath (Join-Path $odessaOutput 'result.txt')
    $shots = Join-Path $odessaOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/Odessa/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

if ($Vortigaunt) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Vortigaunt.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'Vortigaunt.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/HL2FXLibrary.cs') -Destination $runtime
    $fixtureGame = Join-Path $runtime 'FixtureGame.cs'
    $fgText = Get-Content -LiteralPath $fixtureGame -Raw
    $fgText = [regex]::Replace($fgText, '(?s)    public class HL2FXLibrary\r?\n    \{.*?\r?\n    \}\r?\n(?=\}\r?\n\r?\nnamespace GPhys\.Abstracts)', '')
    Set-Content -LiteralPath $fixtureGame -Value $fgText -NoNewline
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Vortigaunt/VortigauntFixture.cs') -Destination $editor
    & python (Join-Path $repo 'Tests/Vortigaunt/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Vortigaunt assets.' }
    $vortOutput = Join-Path $Fixture 'VortigauntOutput'
    New-Item -ItemType Directory -Path $vortOutput -Force | Out-Null
    Invoke-Unity 'VortigauntFixture.Begin' (Join-Path $Fixture 'vortigaunt.log') @()
    if ((Get-Content -LiteralPath (Join-Path $vortOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Vortigaunt fixture failed. See $Fixture\vortigaunt.log."
    }
    Get-Content -LiteralPath (Join-Path $vortOutput 'result.txt')
    Export-NpcClips 'Vortigaunt' $vortOutput @('gallery', 'voice-vortigaunt')
    return
}

if ($Metropolice) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Metropolice.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'Metropolice.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Metropolice/MetropoliceFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/GoldSrcMaps/InfantryChase.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Metropolice/MetropoliceStubs.cs') -Destination $runtime
    & python (Join-Path $repo 'Tests/Metropolice/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the metropolice assets.' }
    $copOutput = Join-Path $Fixture 'MetropoliceOutput'
    New-Item -ItemType Directory -Path $copOutput -Force | Out-Null
    Invoke-Unity 'MetropoliceFixture.Begin' (Join-Path $Fixture 'metropolice.log') @()
    if ((Get-Content -LiteralPath (Join-Path $copOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Metropolice fixture failed. See $Fixture\metropolice.log."
    }
    Get-Content -LiteralPath (Join-Path $copOutput 'result.txt')
    $videos = Join-Path $repo 'Tests/Metropolice/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('chase', 'gallery', 'stunstick', 'manhack', 'repel', 'death')) {
        $framesDir = Join-Path (Join-Path $copOutput $clip) 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export metropolice $clip." }
        Write-Output $mp4
    }
    $shots = Join-Path $copOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/Metropolice/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

function Use-RealHeadcrab {
    $game = Join-Path $runtime 'FixtureGame.cs'
    $text = Get-Content -LiteralPath $game -Raw
    $text = $text.Replace('    public enum HeadcrabType { Normal, Baby }', '').Replace('    public class Headcrab : GPhys.Abstracts.GNPC { }', '')
    $text = $text.Replace('        internal AssetBundle NPCBundle;', "        internal AssetBundle NPCBundle;`r`n        public GameObject HeadcrabCounterpart, SlowHeadcrabCounterpart, PoisonHeadcrabCounterpart, BabyHeadcrabCounterpart;")
    $text = $text.Replace('        public static void PlayNPCHaptic(string npc, string action)', "        public static void PlayEnvironmentalHaptic(string name) { }`r`n        public static void PlayNPCHaptic(string npc, string action)")
    $text = $text.Replace('        internal static int MaxActiveDecals => 128;', "        internal static int MaxActiveDecals => 128;`r`n        internal static GameObject ProjectBlood(RaycastHit hit, Color colour, float size, float lifetime) => null;")
    $text = $text.Replace('        public bool disableThinking;', "        public bool disableThinking;`r`n        protected internal virtual UnityEngine.AI.NavMeshAgent PossessedAgent => GetComponent<UnityEngine.AI.NavMeshAgent>();`r`n        protected internal virtual void UpdatePossessedMotion(Vector3 localVelocity) { }")
    $text = $text.Replace('        public static readonly Plugin Instance = new();', "        public static readonly Plugin Instance = new();`r`n        public static GPhys.Abstracts.GNPC[] EmulateFindGNPC() => UnityEngine.Object.FindObjectsByType<GPhys.Abstracts.GNPC>(FindObjectsSortMode.None);")
    $text = $text.Replace('        protected FixtureNetInt noTarget;', "        public static GPhys.Types.GConsole.ConVar noTarget = new GPhys.Types.GConsole.ConVar(`"notarget`", `"0`");`r`n        protected bool isGrounded;`r`n        public Transform groundCheckPoint;`r`n        public float groundCheckDistance = 0.1f;`r`n        protected float cameraDistance = 15f, cameraHeight = 5f;`r`n        public bool IsGrounded => isGrounded;`r`n        public static bool IsFriendlyAlliance(GNPC npc) => npc != null && (npc.NpcClass == `"Friendly`" || npc.NpcClass == `"Bug`");")
    $text = $text.Replace('        protected virtual void Update() { }', '        protected virtual void Update() { if (!IsDead && groundCheckPoint) isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer); }')
    $text = $text.Replace('SpawnBarnacle(Vector3 p, Quaternion q, BarnacleType _)', 'SpawnBarnacle(Vector3 p, Quaternion q, BarnacleType _ = default)')
    Set-Content -LiteralPath $game -Value $text -NoNewline
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $t = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $t.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') | Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs'), (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs'), (Join-Path $repo 'GPhys/Types/Objects/Hint.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) | Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    $crab = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Headcrab.cs') -Raw
    $crab.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') | Set-Content -LiteralPath (Join-Path $runtime 'Headcrab.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Headcrab/HeadcrabStubs.cs') -Destination $runtime
}

if ($Gonarch) {
    Use-RealHeadcrab
    # Gonarch's stubs add to the shared ones, so let them.
    foreach ($file in 'FixtureGame.cs', 'HeadcrabStubs.cs') {
        $path = Join-Path $runtime $file
        $text = Get-Content -LiteralPath $path -Raw
        foreach ($name in 'PhysNetworking', 'GTHealth', 'HEVSuit', 'BloodSystem', 'GibSystem', 'MusicPlayer', 'DecalSystem', 'Plugin', 'GTPlayer', 'ScreenEffects', 'GlobalEffects') {
            $text = $text -creplace "\bclass $name\b", "partial class $name"
        }
        $text = $text.Replace('public void INTERN_SCREENSHAKE(Vector3 o, float a, float f, float d, float r, bool air) { }', '')
        $text = $text.Replace('        public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType _) => Spawn(p, q);', '')
        $text = $text.Replace('protected bool isDangerous, isMachineryOrPowerful, isCombine;', 'protected bool isDangerous, isCombine; public bool isMachineryOrPowerful;')
        $text = $text.Replace('public Vector3 GetAbsOrigin()', 'public virtual Vector3 GetAbsOrigin()')
        # the real one sends every hit through ApplyDamageAmount, and that's where she turns acid down.
        $text = $text.Replace('if (CanTakeDamageOfType(kind)) ApplyTypedDamage(damage);', 'if (CanTakeDamageOfType(kind)) ApplyDamageAmount(damage, null);')
        $text = [regex]::Replace($text, '(protected virtual void ApplyDamageAmount\(float damage, string cause\)) \{.*\}', '$1 => ApplyTypedDamage(damage);')
        Set-Content -LiteralPath $path -Value $text -NoNewline
    }
    foreach ($name in @('Gonarch')) {
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$name.cs") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    # her effects are real .pcf files, so the real player comes along.
    foreach ($name in 'SourceEffects', 'Objects/Gonarch.Effects', 'Maps/Source/SourceContent', 'Maps/Source/SourceContent.Cubemaps', 'Maps/Source/SourceParticleData', 'Maps/Source/SourceParticleSystem', 'Maps/Source/SourceParticleDrawing') {
        Copy-Item -LiteralPath (Join-Path $repo "GPhys/Types/$name.cs") -Destination $runtime
    }
    Copy-Item -LiteralPath (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/HL2FX/SourceParticles.bytes') -Destination $Fixture
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Gonarch/GonarchStubs.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Gonarch/GonarchFixture.cs'), (Join-Path $PSScriptRoot 'NpcClip.cs') -Destination $editor
    if ($CompileOnly) { Write-Output "Staged in $Fixture"; return }
    & python -I (Join-Path $repo 'Tests/Gonarch/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Gonarch assets.' }
    $gonarchOutput = Join-Path $Fixture 'GonarchOutput'
    New-Item -ItemType Directory -Path $gonarchOutput -Force | Out-Null
    Invoke-Unity 'GonarchFixture.Begin' (Join-Path $Fixture 'gonarch.log') @()
    $verdict = (Get-Content -LiteralPath (Join-Path $gonarchOutput 'result.txt') -Raw).Trim()
    Write-Output $verdict
    Export-NpcClips 'Gonarch' $gonarchOutput @(Get-ChildItem -LiteralPath $gonarchOutput -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'frames') } | ForEach-Object Name)
    if ($verdict -notmatch '^PASS(\r?\n|$)') { throw "Gonarch fixture failed. See $Fixture\gonarch.log." }
    return
}

if ($Headcrab) {
    Use-RealHeadcrab
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/Headcrab/HeadcrabLiveFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $UnityProject 'Assets/Editor/HeadcrabAnimStates.cs') -Destination $editor
    $prefabs = 'Headcrab_P', 'SlowHeadcrab_P', 'PoisonHeadcrab_P', 'BabyHeadcrab_P', 'Ragdolls/HeadcrabRagdoll_P', 'Ragdolls/SlowHeadcrabRagdoll_P', 'Ragdolls/PoisonHeadcrabRagdoll_P', 'Ragdolls/BabyHeadcrabRagdoll_P' |
        ForEach-Object { "BundledAssets/GPhys/Prefabs/$_.prefab" }
    $deps = & python -I (Join-Path $repo 'Tests/Walkers/collect_deps.py') $UnityProject @prefabs 'BundledAssets/GPhys/Audio/Headcrab' 'BundledAssets/GPhys/Animations/HeadcrabClassic' 'BundledAssets/GPhys/Animations/HeadcrabBlack' 'BundledAssets/GPhys/Models/hunter/ministrider_shader.mat'
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the headcrab dependencies.' }
    foreach ($relative in $deps) {
        $source = Join-Path $UnityProject $relative
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
        $destination = Join-Path $Fixture $relative
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $destination -Force
        if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" -Force }
    }
    foreach ($folder in 'HeadcrabClassic', 'HeadcrabBlack') {
        $dst = Join-Path $Fixture "Assets/BundledAssets/GPhys/Animations/$folder"
        New-Item -ItemType Directory -Path $dst -Force | Out-Null
        Copy-Item -Path (Join-Path $UnityProject "Assets/BundledAssets/GPhys/Animations/$folder/*") -Destination $dst -Force
    }
    Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Models/hunter') -Filter 'MinistriderRealtimeLighting.hlsl*' |
        Copy-Item -Destination (Join-Path $Fixture 'Assets/BundledAssets/GPhys/Models/hunter') -Force
    $crabOutput = Join-Path $Fixture 'HeadcrabOutput'
    if (Test-Path -LiteralPath $crabOutput) { Remove-Item -Recurse -Force -LiteralPath $crabOutput }
    New-Item -ItemType Directory -Path $crabOutput -Force | Out-Null
    $method = if ($CompileOnly) { 'HeadcrabLiveFixture.CompileCheck' } else { 'HeadcrabLiveFixture.Begin' }
    $logFile = Join-Path $Fixture 'headcrab.log'
    try { Invoke-Unity $method $logFile @($(if ($HeadcrabOnly) { '-hcOnly'; $HeadcrabOnly })) } catch { Write-Output $_.Exception.Message }
    Select-String -LiteralPath $logFile -Pattern 'error CS' | Select-Object -ExpandProperty Line -Unique | Select-Object -First 60
    if ($CompileOnly) { return }
    $resultFile = Join-Path $crabOutput 'result.txt'
    $verdict = if (Test-Path -LiteralPath $resultFile) { (Get-Content -LiteralPath $resultFile -Raw).Trim() } else { 'no result' }
    $videos = Join-Path $repo 'Tests/Headcrab/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($dir in Get-ChildItem -LiteralPath $crabOutput -Directory) {
        $framesDir = Join-Path $dir.FullName 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "live-$($dir.Name).mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 30 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        Write-Output $mp4
    }
    Copy-Item -LiteralPath $resultFile -Destination (Join-Path $videos 'live-result.txt') -Force -ErrorAction SilentlyContinue
    Write-Output $verdict
    if ($verdict -notmatch '^PASS') { throw "Headcrab live fixture failed. See $logFile." }
    return
}

if ($CombineSoldier) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($name in 'Citizen', 'GActor', 'GPlayerAlly', 'GPlayerCompanion') {
        $source = if ($name -eq 'Citizen') { 'Citizen.cs' } else { "UHDBehaviour/$name.cs" }
        $text = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$source") -Raw
        $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime "$name.cs")
    }
    $text = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/CombineSoldier.cs') -Raw
    $text.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
        Set-Content -LiteralPath (Join-Path $runtime 'CombineSoldier.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/HL2Grenade.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Squad.cs') -Destination $runtime
    $rocketText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/Rocket.cs') -Raw
    ('using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $rocketText) |
        Set-Content -LiteralPath (Join-Path $runtime 'Rocket.cs')
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/CombineSoldier/CombineSoldierFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/GoldSrcMaps/InfantryChase.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/CombineSoldier/CombineSoldierStubs.cs') -Destination $runtime
    & (Join-Path $repo 'Tests/CombineSniper/CopySniper.ps1') $repo $UnityProject $Fixture $runtime $editor
    & python (Join-Path $repo 'Tests/CombineSoldier/collect_assets.py') $UnityProject $Fixture
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the combine soldier assets.' }
    $combineOutput = Join-Path $Fixture 'CombineSoldierOutput'
    New-Item -ItemType Directory -Path $combineOutput -Force | Out-Null
    Invoke-Unity 'CombineSoldierFixture.Begin' (Join-Path $Fixture 'combine_soldier.log') @()
    if ((Get-Content -LiteralPath (Join-Path $combineOutput 'result.txt') -Raw).Trim() -notmatch '^PASS(\r?\n|$)') {
        throw "Combine Soldier fixture failed. See $Fixture\combine_soldier.log."
    }
    Get-Content -LiteralPath (Join-Path $combineOutput 'result.txt')
    $videos = Join-Path $repo 'Tests/CombineSoldier/Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('sniper', 'chase', 'gallery', 'weapons', 'squad', 'cover', 'melee', 'death', 'grenade', 'altfire', 'repel')) {
        $framesDir = Join-Path (Join-Path $combineOutput $clip) 'frames'
        if (!(Test-Path -LiteralPath $framesDir)) { continue }
        $mp4 = Join-Path $videos "$clip.mp4"
        & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export combine soldier $clip." }
        Write-Output $mp4
    }
    $shots = Join-Path $combineOutput 'Screenshots'
    if (Test-Path -LiteralPath $shots) {
        $shotDest = Join-Path $repo 'Tests/CombineSoldier/Screenshots'
        New-Item -ItemType Directory -Path $shotDest -Force | Out-Null
        Copy-Item -Path (Join-Path $shots '*.png') -Destination $shotDest -Force
        Write-Output $shotDest
    }
    return
}

if ($PortalTraversal) {
    foreach ($file in 'Portal.cs','PortalPose.cs','PortalPlayerTransit.cs','PortalRigPreview.cs','MirrorReflection.cs','Objects/PortalObject.cs') {
        Copy-Item -LiteralPath (Join-Path $repo "GPhys/Types/$file") -Destination $runtime
    }
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/FixturePortalBindings.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/PortalTraversalFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Shaders/MirrorShader.shader') -Destination (Join-Path $Fixture 'Assets')
    Invoke-Unity 'PortalTraversalFixture.Begin' (Join-Path $Fixture 'portal-traversal.log') @()
    return
}

if ($SourceMaps -or $SourceOtherGames -or $SourcePortal -or $SourceStation -or $SourceEntities -or $SourceVideo -or $SourceIntro -or $BuildSourceHdrShader) {
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Choreo/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    foreach ($file in Get-ChildItem (Join-Path $repo 'GPhys/Types/Studio/*.cs')) { Copy-Item -LiteralPath $file.FullName -Destination $runtime }
    Copy-Item -Path (Join-Path $repo 'GPhys/Types/Maps/Source/*.cs') -Exclude 'SourceRoom.cs','MapManager.Source.cs','SourceSwimming.cs','SourceGameHooks.cs' -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Billboard.cs'),(Join-Path $repo 'GPhys/Types/Rope.cs'),(Join-Path $repo 'GPhys/Types/RadarSystem.cs') -Destination $runtime
    foreach ($pathSource in 'PathCorner', 'PathTrack', 'NpcPath', 'NpcPathMotor') {
        Copy-Item -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$pathSource.cs") -Destination $runtime
    }
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceMapVideoStubs.cs') -Destination $runtime
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceCollisionFixture.cs'),(Join-Path $repo 'Tests/SourceMaps/SourceGeometryDiagnostic.cs'),(Join-Path $repo 'Tests/SourceMaps/SourceWaterFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/Showcase/gphys_showcase.bsp') -Destination $Fixture
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceMapFixture.cs'),(Join-Path $repo 'Tests/SourceMaps/SourceEntityFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceMapVideoFixture.cs') -Destination $editor
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/SourceHDR.shader') -Destination (Join-Path $Fixture 'Assets')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/SourceSurface.shader') -Destination (Join-Path $Fixture 'Assets')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/SourceSkybox.shader') -Destination (Join-Path $Fixture 'Assets')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/SourceDetail.shader') -Destination (Join-Path $Fixture 'Assets')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/SourceIntro.shader') -Destination (Join-Path $Fixture 'Assets')
    Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/SourceEffects.cs') -Destination $runtime
    if ($SourceEntities -or $SourceStation) {
        & python -I (Join-Path $repo 'Tests/SourceMaps/PackParticles.py') --game $SourceGame --out (Join-Path $Fixture 'SourceParticles.bytes')
        if ($LASTEXITCODE -ne 0) { throw 'The particle pack could not be built.' }
    }
    if ($BuildSourceHdrShader) {
        Invoke-Unity 'SourceMapFixture.BuildHdrShader' (Join-Path $Fixture 'source-hdr-shader.log') @('-quit')
        return
    }
    if ($SourceIntro) {
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/SourceMaps/SourceIntroFixture.cs') -Destination $editor
        foreach ($file in 'SourceMapFixture', 'SourceEntityFixture', 'SourceMapVideoFixture', 'SourceCollisionFixture', 'SourceGeometryDiagnostic', 'SourceWaterFixture') {
            Remove-Item -LiteralPath (Join-Path $editor "$file.cs") -ErrorAction SilentlyContinue
        }
        '-define:REAL_STORY_NPCS' | Set-Content -LiteralPath (Join-Path $Fixture 'Assets/csc.rsp')
        Invoke-Unity 'SourceIntroFixture.Begin' (Join-Path $Fixture 'source-intro.log') @()
        $verdict = Get-Content -LiteralPath (Join-Path $Fixture 'SourceIntroOutput/result.txt') -Raw
        if ($verdict.Trim() -notmatch '^PASS') { throw "Source intro fixture failed. See $Fixture\source-intro.log." }
        Write-Output $verdict
        return
    }
    if ($SourceVideo) {
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/GoldSrcMaps/GoldSrcCampaignVideo.cs') -Destination $editor -Force
        Invoke-Unity 'SourceMapVideoFixture.Begin' (Join-Path $Fixture 'source-video.log') @('-sourceVideo')
        $videoOutput = Join-Path $Fixture 'SourceMapVideoOutput'
        $verdict = Get-Content -LiteralPath (Join-Path $videoOutput 'result.txt') -Raw
        if ($verdict.Trim() -notmatch '^PASS') { throw "Source map video fixture failed. See $Fixture\source-video.log." }
        Get-Content -LiteralPath (Join-Path $videoOutput 'result.txt')
        $videos = Join-Path $repo 'Tests/SourceMaps/Videos'
        $shots = Join-Path $repo 'Tests/SourceMaps/Screenshots'
        New-Item -ItemType Directory -Path $videos, $shots -Force | Out-Null
        $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
        foreach ($clip in Get-ChildItem -LiteralPath $videoOutput -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'frames') }) {
            $framesDir = Join-Path $clip.FullName 'frames'
            $mp4 = Join-Path $videos ($clip.Name + '.mp4')
            & $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $framesDir '%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
            if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export source map $($clip.Name)." }
            Write-Output $mp4
        }
        Get-ChildItem -LiteralPath $videoOutput -Filter '*.jpg' | Copy-Item -Destination $shots -Force
        Write-Output $shots
        return
    }
    $options = if ($SourcePortal) { @('-sourcePortal') } elseif ($SourceStation) { @('-sourceStation') } elseif ($SourceEntities) { @('-sourceEntities') }
        elseif ($SourceOtherGames) { @('-sourceOtherGames') } else { @() }
    Invoke-Unity 'SourceMapFixture.Begin' (Join-Path $Fixture 'source-maps.log') $options
    return
}

if ($Roach) {
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/GoldSrcMaps/RoachFixture.cs') -Destination $editor
    Invoke-Unity 'RoachFixture.Begin' (Join-Path $Fixture 'roach.log') @()
    return
}

if ($RetroTargeting) {
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/GoldSrcMaps/RetroTargetingFixture.cs') -Destination $editor
    Invoke-Unity 'RetroTargetingFixture.Run' (Join-Path $Fixture 'retro-targeting.log') @('-quit')
    return
}

if ($RetroHeadcrab -or $RetroBullsquid -or $RetroHoundeye -or $RetroZombie -or $RetroApache -or $RetroFlock -or $RetroBarnacle -or $RetroISlave -or $RetroOsprey -or $PitDrone -or $Voltigore -or $Shockroach -or $ShockTrooper -or $Pitworm -or $Geneworm) {
    $assets = 'Assets/BundledAssets/GPhys'
    $name = if ($Geneworm) { 'Geneworm' } elseif ($Pitworm) { 'Pitworm' } elseif ($ShockTrooper) { 'ShockTrooper' } elseif ($Shockroach) { 'Shockroach' } elseif ($Voltigore) { 'Voltigore' } elseif ($PitDrone) { 'PitDrone' } elseif ($RetroOsprey) { 'RetroOsprey' } elseif ($RetroISlave) { 'RetroISlave' } elseif ($RetroBarnacle) { 'RetroBarnacle' } elseif ($RetroFlock) { 'RetroFlock' } elseif ($RetroApache) { 'RetroApache' } elseif ($RetroZombie) { 'RetroZombie' } elseif ($RetroHoundeye) { 'RetroHoundeye' } elseif ($RetroBullsquid) { 'RetroBullsquid' } else { 'RetroHeadcrab' }
    $slug = if ($Geneworm) { 'geneworm' } elseif ($Pitworm) { 'pitworm' } elseif ($ShockTrooper) { 'shock-trooper' } elseif ($Shockroach) { 'shockroach' } elseif ($Voltigore) { 'voltigore' } elseif ($PitDrone) { 'pit-drone' } elseif ($RetroOsprey) { 'retro-osprey' } elseif ($RetroISlave) { 'retro-islave' } elseif ($RetroBarnacle) { 'retro-barnacle' } elseif ($RetroFlock) { 'retro-flock' } elseif ($RetroApache) { 'retro-apache' } elseif ($RetroZombie) { 'retro-zombie' } elseif ($RetroHoundeye) { 'retro-houndeye' } elseif ($RetroBullsquid) { 'retro-bullsquid' } else { 'retro-headcrab' }
    Copy-Item -LiteralPath (Join-Path $UnityProject "$assets.meta") -Destination (Join-Path $Fixture "$assets.meta")
    $assetPaths = @('Models/retrosquid', 'Models/retroheadcrab', 'Audio/Bullsquid', 'Audio/Headcrab/retro',
            'Models/hunter/ministrider_shader.shadergraph', 'Models/hunter/ministrider_shader.shadergraph.meta',
            'Models/hunter/MinistriderRealtimeLighting.hlsl', 'Models/hunter/MinistriderRealtimeLighting.hlsl.meta',
            'Models/bettergarg/Effects/Gargantua Sprite.shadergraph', 'Models/bettergarg/Effects/Gargantua Sprite.shadergraph.meta',
            'Icons/sprites/bigspit.png', 'Icons/sprites/bigspit.png.meta',
            'Prefabs/RetroBullsquid_P.prefab', 'Prefabs/RetroBullsquid_P.prefab.meta',
            'Prefabs/RetroHeadcrab_P.prefab', 'Prefabs/RetroHeadcrab_P.prefab.meta')
    if ($RetroHoundeye) {
        $assetPaths += @('Models/retrohoundeye', 'Audio/Houndeye', 'Prefabs/RetroHoundeye_P.prefab', 'Prefabs/RetroHoundeye_P.prefab.meta')
    }
    if ($RetroZombie) {
        $assetPaths += @('Models/retrozombie', 'Audio/Zombie', 'Prefabs/RetroZombie_P.prefab', 'Prefabs/RetroZombie_P.prefab.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroZombie/RetroZombieFixture.cs') -Destination $editor
    }
    if ($RetroOsprey) {
        $assetPaths += @('Models/retroosprey', 'Models/retroapache/Effects', 'Audio/Apache/retro', 'Prefabs/Gibs/Osprey',
            'Prefabs/RetroOsprey_P.prefab', 'Prefabs/RetroOsprey_P.prefab.meta',
            'Audio/Weapons/mortarhit.wav', 'Audio/Weapons/mortarhit.wav.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroOsprey/RetroOspreyFixture.cs') -Destination $editor
    }
    if ($RetroApache) {
        $assetPaths += @('Models/retroapache', 'Audio/Apache/Retro', 'Prefabs/RetroApache_P.prefab', 'Prefabs/RetroApache_P.prefab.meta',
            'Audio/Weapons/rocket1.wav', 'Audio/Weapons/rocket1.wav.meta', 'Audio/Weapons/mortarhit.wav', 'Audio/Weapons/mortarhit.wav.meta', 'Audio/Turret/turr_tu_fire1.wav', 'Audio/Turret/turr_tu_fire1.wav.meta',
            'Icons/particle/smokestackfallback.png', 'Icons/particle/smokestackfallback.png.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroApache/RetroApacheFixture.cs') -Destination $editor
    }
    if ($RetroFlock) {
        $assetPaths += @('Models/retroboid', 'Models/retroaflock', 'Audio/Boid',
            'Prefabs/RetroBoid_P.prefab', 'Prefabs/RetroBoid_P.prefab.meta',
            'Prefabs/RetroAflock_P.prefab', 'Prefabs/RetroAflock_P.prefab.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroFlock/RetroFlockFixture.cs') -Destination $editor
    }
    if ($RetroBarnacle) {
        if ($BarnacleNpcAnimations) {
            foreach ($folder in 'betterscience','betterhgrunt','betterbarney/Clips') {
                $clips = Get-ChildItem -LiteralPath (Join-Path $UnityProject "$assets/Models/$folder") -File |
                    Where-Object Name -Match 'barnacle(d[1-4]Action|hit|pull|crunch|chew)\.anim(\.meta)?$'
                foreach ($clip in $clips) { $assetPaths += "Models/$folder/$($clip.Name)" }
            }
        }
        $assetPaths += @('Models/retrobarnacle', 'Audio/Barnacle/Retro', 'Prefabs/RetroBarnacle_P.prefab', 'Prefabs/RetroBarnacle_P.prefab.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroBarnacle/RetroBarnacleFixture.cs') -Destination $editor
    }
    if ($RetroISlave) {
        Copy-Item -LiteralPath (Join-Path $repo "GPhys/Types/Objects/Beam.cs") -Destination $runtime
        $assetPaths += @('Models/retroslave', 'Audio/Vortigaunt/retro', 'Audio/Zombie',
            'Shaders/cs_text.shader', 'Shaders/cs_text.shader.meta',
            'Models/fremen/eye-reflection-cubemap-.png', 'Models/fremen/eye-reflection-cubemap-.png.meta',
            'Prefabs/RetroASlave_P.prefab', 'Prefabs/RetroASlave_P.prefab.meta')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroISlave/RetroISlaveFixture.cs') -Destination $editor
    }
    if ($PitDrone) {
        $assetPaths += @('Models/betterpitdrone', 'Audio/Pitdrone',
            'Prefabs/PitDrone_P.prefab', 'Prefabs/PitDrone_P.prefab.meta',
            'Prefabs/PitDroneSpike_P.prefab', 'Prefabs/PitDroneSpike_P.prefab.meta',
            'Audio/Weapons/xbow_hit1.wav', 'Audio/Weapons/xbow_hit1.wav.meta',
            'Audio/Weapons/xbow_hitbod1.wav', 'Audio/Weapons/xbow_hitbod1.wav.meta',
            'Audio/Common/bodysplat.wav', 'Audio/Common/bodysplat.wav.meta')
        foreach ($index in 1..7) {
            $gib = 'Prefabs/Gibs/pit_drone_gib_0{0}.prefab' -f $index
            $assetPaths += @($gib, "$gib.meta")
        }
        foreach ($pitSource in 'RaceX/PitFamily/PitDrone', 'RaceX/PitFamily/PitDroneSpike') {
            $pitText = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$pitSource.cs") -Raw
            $pitText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
                Set-Content -LiteralPath (Join-Path $runtime (Split-Path -Leaf "$pitSource.cs"))
        }
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/PitDrone/PitDroneFixture.cs'),
            (Join-Path $repo 'Tests/PitDrone/PitDroneAssets.cs') -Destination $editor
    }
    if ($Voltigore) {
        $assetPaths += @('Models/bettervoltigore', 'Audio/Voltigore',
            'Prefabs/Voltigore_P.prefab', 'Prefabs/Voltigore_P.prefab.meta',
            'Prefabs/VoltigoreBaby_P.prefab', 'Prefabs/VoltigoreBaby_P.prefab.meta',
            'Audio/BigMama/claw_strike1.wav', 'Audio/BigMama/claw_strike1.wav.meta',
            'Audio/BigMama/claw_strike2.wav', 'Audio/BigMama/claw_strike2.wav.meta',
            'Audio/BigMama/claw_strike3.wav', 'Audio/BigMama/claw_strike3.wav.meta',
            'Audio/Zombie/claw_miss1.wav', 'Audio/Zombie/claw_miss1.wav.meta',
            'Audio/Zombie/claw_miss2.wav', 'Audio/Zombie/claw_miss2.wav.meta',
            'Audio/Debris/beamstart2.wav', 'Audio/Debris/beamstart2.wav.meta',
            'Audio/Common/bodysplat.wav', 'Audio/Common/bodysplat.wav.meta')
        foreach ($voltSource in 'RaceX/ShockFamily/Heavy/VoltigoreFamily', 'RaceX/ShockFamily/Heavy/Voltigore',
                'RaceX/ShockFamily/Heavy/BabyVoltigore', 'RaceX/ShockFamily/Heavy/VoltigoreChargedBolt') {
            $voltText = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$voltSource.cs") -Raw
            $voltText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
                Set-Content -LiteralPath (Join-Path $runtime (Split-Path -Leaf "$voltSource.cs"))
        }
        Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Billboard.cs'),
            (Join-Path $repo 'GPhys/Types/ASOPM.cs'),
            (Join-Path $repo 'GPhys/Abstracts/Singleton.cs') -Destination $runtime
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/Voltigore/VoltigoreFixture.cs'),
            (Join-Path $repo 'Tests/Voltigore/VoltigoreAssets.cs') -Destination $editor
    }
    if ($Shockroach) {
        $assetPaths += @('Models/bettershockrifle', 'Audio/Shockroach',
            'Prefabs/Shockroach_P.prefab', 'Prefabs/Shockroach_P.prefab.meta')
        $roachText = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/RaceX/ShockFamily/ShockRoach.cs') -Raw
        $roachText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
            Set-Content -LiteralPath (Join-Path $runtime 'Shockroach.cs')
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/Shockroach/ShockroachFixture.cs'),
            (Join-Path $repo 'Tests/Shockroach/ShockroachAssets.cs') -Destination $editor
    }
    if ($ShockTrooper) {
        $assetPaths += @('Models/betterstrooper', 'Audio/Shocktrooper',
            'Models/bettershockrifle', 'Audio/Shockroach',
            'Prefabs/ShockTrooper_P.prefab', 'Prefabs/ShockTrooper_P.prefab.meta',
            'Prefabs/Shockroach_P.prefab', 'Prefabs/Shockroach_P.prefab.meta',
            'Prefabs/ShockProjectile_P.prefab', 'Prefabs/ShockProjectile_P.prefab.meta',
            'Prefabs/SporeGrenade_P.prefab', 'Prefabs/SporeGrenade_P.prefab.meta',
            'Audio/Weapons/shock_fire.wav', 'Audio/Weapons/shock_fire.wav.meta')
        foreach ($index in 1..7) {
            $gib = 'Prefabs/Gibs/strooper_gib_0{0}.prefab' -f $index
            $assetPaths += @($gib, "$gib.meta")
        }
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/ShockTrooper/ShockTrooperFixture.cs'),
            (Join-Path $repo 'Tests/ShockTrooper/ShockTrooperAssets.cs') -Destination $editor
    }
    if ($ShockTrooper -or $PitDrone) {
        foreach ($stSource in 'RaceX/ShockFamily/ShockTrooper', 'RaceX/ShockFamily/ShockTrooperEffects',
                'RaceX/ShockFamily/Spore', 'RaceX/ShockFamily/ShockRoach') {
            $stText = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$stSource.cs") -Raw
            if ($stSource -eq 'RaceX/ShockFamily/ShockTrooper') {
                $stText = 'using static GPhys.Types.FixtureUsings;' + [Environment]::NewLine + $stText
            }
            $stText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
                Set-Content -LiteralPath (Join-Path $runtime (Split-Path -Leaf "$stSource.cs"))
        }
        Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/SentencesSystem.cs'),
            (Join-Path $repo 'GPhys/Abstracts/Singleton.cs'),
            (Join-Path $repo 'GPhys/Types/Billboard.cs') -Destination $runtime
    }
    if ($Pitworm) {
        $assetPaths += @('Models/betterpitworm', 'Audio/Pitworm',
            'Prefabs/Pitworm_P.prefab', 'Prefabs/Pitworm_P.prefab.meta')
        foreach ($pwSource in 'RaceX/PitFamily/Pitworm') {
            $pwText = Get-Content -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$pwSource.cs") -Raw
            $pwText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
                Set-Content -LiteralPath (Join-Path $runtime (Split-Path -Leaf "$pwSource.cs"))
        }
        Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Billboard.cs') -Destination $runtime
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/Pitworm/PitwormFixture.cs'),
            (Join-Path $repo 'Tests/Pitworm/PitwormAssets.cs') -Destination $editor
    }
    if ($Geneworm) {
        $assetPaths += @('Models/bettergeneworm', 'Audio/Geneworm',
            'Prefabs/Geneworm_P.prefab', 'Prefabs/Geneworm_P.prefab.meta')
        foreach ($gwFile in @('Geneworm.cs', 'GenewormEffects.cs', 'GenewormSpawn.cs')) {
            $gwText = Get-Content -LiteralPath (
                Join-Path $repo "GPhys/Types/Objects/RaceX/StandFamily/$gwFile") -Raw
            $gwText.Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType') |
                Set-Content -LiteralPath (Join-Path $runtime $gwFile)
        }
        Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Billboard.cs') -Destination $runtime
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/Geneworm/GenewormFixture.cs'),
            (Join-Path $repo 'Tests/Geneworm/GenewormAssets.cs') -Destination $editor
    }
    if ($RetroHoundeye -or $RetroZombie -or $RetroApache -or $RetroFlock -or $RetroBarnacle -or $RetroISlave -or $RetroOsprey) {
        Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroHoundeye/RetroHoundeyeFixture.cs') -Destination $editor
    }
    foreach ($path in $assetPaths) {
        $destination = Join-Path $Fixture "$assets/$path"
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        if (Test-Path -LiteralPath (Join-Path $UnityProject "$assets/$path") -PathType Container) {
            New-Item -ItemType Directory -Path $destination -Force | Out-Null
            Copy-Item -Path (Join-Path $UnityProject "$assets/$path/*") -Destination $destination -Recurse -Force
        } else {
            Copy-Item -LiteralPath (Join-Path $UnityProject "$assets/$path") -Destination $destination
        }
    }
    Copy-Item -LiteralPath (Join-Path $repo 'Tests/RetroBullsquid/RetroBullsquidFixture.cs'),
        (Join-Path $repo 'Tests/RetroHeadcrab/RetroHeadcrabFixture.cs') -Destination $editor
    $method = if ($RetroBarnacle -and $BarnacleNpcAnimations) { 'RetroBarnacleFixture.BeginNpcChecks' } elseif ($RetroBarnacle -and !$Video) { 'RetroBarnacleFixture.BeginChecks' } else { "${name}Fixture.Begin" }
    Invoke-Unity $method (Join-Path $Fixture "$slug.log") @()
    $retroOutput = Join-Path $Fixture "${name}Output"
    if ((Get-Content -LiteralPath (Join-Path $retroOutput 'result.txt') -Raw).Trim() -ne 'PASS') {
        throw "$name fixture failed. See $Fixture\$slug.log."
    }
    if ($RetroBarnacle -and (!$Video -or $BarnacleNpcAnimations)) { return }
    $movie = Join-Path $retroOutput "$slug.mp4"
    $audio = if ($RetroHoundeye -or $RetroZombie -or $RetroApache -or $RetroFlock -or $RetroBarnacle -or $RetroISlave -or $RetroOsprey) { @('-i', (Join-Path $retroOutput 'listener.wav'), '-c:a', 'aac') } else { @() }
    & ffmpeg -y -hide_banner -loglevel error -framerate 30 -i (Join-Path $retroOutput 'frames/%04d.jpg') @audio -c:v libx264 -crf 19 -pix_fmt yuv420p -movflags +faststart $movie
    if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export the $name test." }
    Write-Output $movie
    return
}

if ($BuildShader) {
    Invoke-Unity 'GoldSrcMapRegression.BuildShader' (Join-Path $Fixture 'shader.log') @('-quit')
    $shaderBundle = Join-Path $output 'gphys-goldsrc-bsp'
}
$result = Join-Path $output 'result.txt'
if (Test-Path -LiteralPath $result) {
    Move-Item -LiteralPath $result -Destination (Join-Path $output ("result-{0}.txt" -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
}
$options = @(
    '-goldSrcShaderBundle', ('"{0}"' -f $shaderBundle), '-goldSrcLoadingBundle', ('"{0}"' -f $loadingBundle)
)
if ($NpcVisuals) {
    $options += @('-goldSrcNpcBundle', ('"{0}"' -f (Join-Path $UnityProject 'Assets/StreamingAssets/gphys')))
}
if ($Video) {
    $videoOutput = Join-Path $output ("Video-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    $options += @('-goldSrcVideoFolder', ('"{0}"' -f $videoOutput))
}
if ($CampaignAudit) { $options += '-goldSrcCampaignAudit' }
if ($MapMechanics) { $options += '-goldSrcMapMechanics' }
if ($Assassins) { $options += '-goldSrcAssassins' }
if ($Stereo) { $options += '-goldSrcStereo' }
if ($OnlyMap) { $options += '-goldSrcOnlyMap', $OnlyMap }
Invoke-Unity 'GoldSrcMapRegression.Run' (Join-Path $Fixture 'goldsrc.log') $options
if ((Get-Content -LiteralPath $result -Raw).Trim() -ne 'PASS') {
    throw "GoldSrc fixture failed. See $Fixture\goldsrc.log."
}
if ($Video) {
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    foreach ($clip in @('effects','tram')) {
        $frames = Join-Path (Join-Path $videoOutput $clip) '%04d.jpg'
        $mp4 = Join-Path $videoOutput "$clip.mp4"
        & $ffmpeg -hide_banner -loglevel error -framerate 20 -i $frames -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $mp4
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export $clip." }
        Write-Output $mp4
    }
}
Write-Output $output
