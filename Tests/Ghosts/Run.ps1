param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Project = (Join-Path $env:TEMP "GPhysGhostTest-$([Guid]::NewGuid().ToString('N'))")
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Project) { throw 'Use a fresh ghost fixture directory.' }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
New-Item -ItemType Directory -Path "$Project/Assets", "$Project/Packages", "$Project/ProjectSettings" -Force | Out-Null
@{ dependencies = @{
    'com.unity.modules.ai' = '1.0.0'
    'com.unity.modules.physics' = '1.0.0'
    'com.unity.modules.jsonserialize' = '1.0.0'
    'com.unity.modules.ui' = '1.0.0'
    'com.unity.modules.animation' = '1.0.0'
} } | ConvertTo-Json | Set-Content -LiteralPath "$Project/Packages/manifest.json"
'm_EditorVersion: 6000.0.57f1' | Set-Content -LiteralPath "$Project/ProjectSettings/ProjectVersion.txt"
$slice = Join-Path $repo 'Tests/SourceSlice/Slice.ps1'
& $slice -Source "$repo/GPhys/Types/Networking/GhostSystem.cs" -Destination "$Project/Assets" -Keep GhostMotion, GhostMatch, GhostRounds
& $slice -Source "$repo/GPhys/Types/GameModes/BeTheMonster.cs" -Destination "$Project/Assets" -Keep BeTheMonster
foreach ($source in @('Types/GameModes/CaptureTheFlag.cs', 'Types/GameModes/CaptureTheFlagArena.cs',
    'Types/GameModes/GameModeManager.cs',
    'Types/Objects/RetroPlayerTargets.cs', 'Types/Networking/WeaponNetworkMessage.cs', 'PhysNetwork/PhysNetworking.Possession.cs',
    'Abstracts/CGPhysGameMode.cs', 'Types/PathFinder.RuntimeMap.cs')) {
    Copy-Item -LiteralPath "$repo/GPhys/$source" -Destination "$Project/Assets"
}
Copy-Item -LiteralPath "$PSScriptRoot/GhostRegression.cs", "$PSScriptRoot/GhostTestBindings.cs" -Destination "$Project/Assets"
$log = "$Project/ghosts.log"
$editor = Start-Process -FilePath $Unity -ArgumentList @('-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $Project),
    '-executeMethod', 'GhostRegression.Begin', '-logFile', ('"{0}"' -f $log), '-job-worker-count', '2') -WindowStyle Hidden -PassThru
Write-Output "Ghost fixture $Project"
Wait-Process -InputObject $editor -Timeout 180
$result = "$Project/ghost-result.txt"
if ($editor.ExitCode -ne 0 -or !(Test-Path -LiteralPath $result) -or (Get-Content -Raw $result) -ne 'PASS') {
    throw "Ghost fixture failed. See $log."
}
Select-String -Path $log -Pattern 'PASS '
