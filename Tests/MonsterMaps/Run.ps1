param(
    [string]$Map = 'facility',
    [string]$Stages = 'all',
    [string]$Fixture,
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Output = (Join-Path $PSScriptRoot "Review/$Map")
)
$ErrorActionPreference = 'Stop'
if (!$Fixture) {
    $testerFixtures = Join-Path $env:USERPROFILE 'GPhysUnityTester/Fixtures'
    $fixtureRoot = if (Test-Path -LiteralPath $testerFixtures -PathType Container) { $testerFixtures } else { $env:TEMP }
    $Fixture = Join-Path $fixtureRoot 'GPhysUberShaderFixture'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$target = Join-Path $Fixture 'Assets/MonsterMaps'
New-Item -ItemType Directory -Force $target | Out-Null
Get-ChildItem $target -Filter '*.cs' | Remove-Item
Get-ChildItem (Join-Path $root 'GPhys/Types/GameModes') -Filter 'MonsterMap*.cs' | Where-Object Name -ne 'MonsterMapPropSync.cs' |
    Copy-Item -Destination $target
Copy-Item (Join-Path $PSScriptRoot 'MonsterMapPreview.cs') -Destination $target
New-Item -ItemType Directory -Force $Output | Out-Null
Get-ChildItem $Output -Filter '*.png' | Remove-Item
$log = Join-Path $Output 'preview.log'
$bundle = Join-Path $UnityProject 'Assets/StreamingAssets/gphys'
$editor = Start-Process -FilePath $Unity -ArgumentList @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'MonsterMapPreview.Run', '-logFile', ('"{0}"' -f $log),
    '-mapName', $Map, '-mapStages', $Stages, '-mapOutput', ('"{0}"' -f $Output), '-mapBundle', ('"{0}"' -f $bundle)) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 900
if ($editor.ExitCode -ne 0) { throw "Monster map preview failed. See $log." }
Get-Content (Join-Path $Output 'result.txt')
