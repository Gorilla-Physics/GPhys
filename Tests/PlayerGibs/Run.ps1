param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$BodyMesh = (Join-Path $env:USERPROFILE 'GPhysUnity\Assets\GorillaTag\Ripped\Mesh\gorilla_3.asset'),
    [string]$DecalDir = (Join-Path $env:USERPROFILE 'GPhysUnity\Assets\BundledAssets\GPhys\Icons\Decals'),
    [string]$OutDir = (Join-Path $PSScriptRoot 'shots'),
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysGibTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (-not (Test-Path -LiteralPath $BodyMesh -PathType Leaf)) { throw "Body mesh not found at $BodyMesh." }
$splats = 1..8 | ForEach-Object { Join-Path $DecalDir "blood$_.png" }
foreach ($splat in $splats) { if (-not (Test-Path -LiteralPath $splat -PathType Leaf)) { throw "Blood splat not found at $splat." } }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Assets/Gore', 'Assets/Body', 'Assets/Blood', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'
Get-ChildItem -LiteralPath (Join-Path $repo 'GPhys/Types/Gore') -Filter '*.cs' |
    Where-Object { $_.Name -notin 'GorillaGibber.cs', 'GibRigCosmetics.cs' } |
    Copy-Item -Destination (Join-Path $assets 'Gore')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GibFixture.cs'),
    (Join-Path $repo 'Tests/PropPickup/CarryFixtureBindings.cs'),
    (Join-Path $repo 'GPhys/Types/PlayerPhysicsHand.cs'),
    (Join-Path $repo 'GPhys/Types/PlayerPropCarry.cs'),
    (Join-Path $repo 'GPhys/Types/VehicleHandCollisions.cs'),
    (Join-Path $repo 'GPhys/Types/Rope.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/Ragdoll.cs') -Destination $assets
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GibFixtureBuild.cs') -Destination (Join-Path $assets 'Editor')
Copy-Item -LiteralPath $BodyMesh, "$BodyMesh.meta" -Destination (Join-Path $assets 'Body')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GibFixtureBlood.shader') -Destination $assets
Copy-Item -LiteralPath $splats -Destination (Join-Path $assets 'Blood')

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
Write-Output "Gib test project $($project.FullName)"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-job-worker-count', '3', '-projectPath', ('"{0}"' -f $project.FullName), '-executeMethod', 'GibFixtureBuild.Build', '-logFile', ('"{0}"' -f $buildLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 600
if ($editor.ExitCode -ne 0) { throw "Gib test player build failed. See $buildLog." }

$player = Start-Process -FilePath (Join-Path $project.FullName 'Player/GibFixture.exe') -ArgumentList @(
    '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-force-d3d11',
    '-gibOut', ('"{0}"' -f $OutDir), '-logFile', ('"{0}"' -f $playerLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $player -Timeout 120
$result = Join-Path $OutDir 'result.txt'
if (-not (Test-Path -LiteralPath $result)) { throw "The gib player did not report a result. See $playerLog." }
$message = Get-Content -Raw -LiteralPath $result
Write-Output $message
if ($message -notmatch '(?m)^PASS') { throw "Gib fixture failed. See $playerLog." }
