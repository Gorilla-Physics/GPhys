param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$OutDir = (Join-Path $PSScriptRoot 'shots'),
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysMonsterTest-$([Guid]::NewGuid().ToString('N'))"),
    [string]$ModelSource = (Join-Path $env:USERPROFILE "GPhysUnity/Assets/BundledAssets/BeTheMonster/Models"),
    [string]$AudioSource = (Join-Path $env:USERPROFILE "GPhysUnity/Assets/BundledAssets/BeTheMonster/Audio")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$modelFiles = foreach ($name in 'chainsaw_monster.gpmm', 'chainsaw_monster_parts.png', 'chainsaw_monster_chain.png', 'chainsaw_monster_rig.txt') {
    Get-Item -LiteralPath (Join-Path $ModelSource $name)
}
$audioClips = foreach ($filter in 'monster_*.wav', 'gore_*.wav') {
    $clips = @(Get-ChildItem -LiteralPath $AudioSource -File -Filter $filter)
    if ($clips.Count -eq 0) { throw "No clips matching $filter in $AudioSource." }
    $clips
}

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Assets/Gore', 'Assets/Monster', 'Assets/Models', 'Assets/Sounds', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'
$slice = Join-Path $repo 'Tests/SourceSlice/Slice.ps1'
& $slice -Source (Join-Path $repo 'GPhys/Types/Monster/ChainsawMonster.cs') -Destination (Join-Path $assets 'Monster') -Drop ChainsawMonster, MonsterBundleAssets
& $slice -Source (Join-Path $repo 'GPhys/Types/GibSystem.cs') -Destination (Join-Path $assets 'Gore') -Drop GibSystem, GorillaGibber, GibRigCosmetics
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MonsterFixture.cs'),
    (Join-Path $repo 'Tests/PropPickup/CarryFixtureBindings.cs'),
    (Join-Path $repo 'GPhys/Types/PlayerPhysicsHand.cs'),
    (Join-Path $repo 'GPhys/Types/PlayerPropCarry.cs'),
    (Join-Path $repo 'GPhys/Types/VehicleHandCollisions.cs'),
    (Join-Path $repo 'GPhys/Types/Rope.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/Ragdoll.cs') -Destination $assets
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MonsterFixtureBuild.cs'), (Join-Path $PSScriptRoot 'ChainsawMonsterBundle.cs') -Destination (Join-Path $assets 'Editor')
Copy-Item -LiteralPath $modelFiles.FullName -Destination (Join-Path $assets 'Models')
Copy-Item -LiteralPath $audioClips.FullName -Destination (Join-Path $assets 'Sounds')

$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{
    dependencies = @{
        'com.unity.modules.animation' = '1.0.0'
        'com.unity.modules.audio' = '1.0.0'
        'com.unity.modules.imageconversion' = '1.0.0'
        'com.unity.modules.particlesystem' = '1.0.0'
        'com.unity.modules.physics' = '1.0.0'
    }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$buildLog = Join-Path $project.FullName 'build.log'
$playerLog = Join-Path $project.FullName 'player.log'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Write-Output "Monster test project $($project.FullName)"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-job-worker-count', '3', '-projectPath', ('"{0}"' -f $project.FullName), '-executeMethod', 'MonsterFixtureBuild.Build', '-logFile', ('"{0}"' -f $buildLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 900
if ($editor.ExitCode -ne 0) { throw "Monster test player build failed. See $buildLog." }

$player = Start-Process -FilePath (Join-Path $project.FullName 'Player/MonsterFixture.exe') -ArgumentList @(
    '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-force-d3d11',
    '-monsterOut', ('"{0}"' -f $OutDir), '-logFile', ('"{0}"' -f $playerLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $player -Timeout 180
$result = Join-Path $OutDir 'result.txt'
if (-not (Test-Path -LiteralPath $result)) { throw "The monster player did not report a result. See $playerLog." }
$message = Get-Content -Raw -LiteralPath $result
Write-Output $message
if ($message -notmatch '(?m)^PASS') { throw "Monster fixture failed. See $playerLog." }
