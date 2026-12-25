param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Fixture = (Join-Path $env:TEMP "GPhysCombineBall-$([Guid]::NewGuid().ToString('N'))")
)

# only reads from $UnityProject, everything is built in a throwaway project.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
foreach ($folder in 'Assets/Editor', 'Packages', 'ProjectSettings') { New-Item -ItemType Directory -Force (Join-Path $Fixture $folder) | Out-Null }
Copy-Item "$repo/GPhys/Types/Objects/CombineBall.cs", "$repo/GPhys/Types/HL2FXLibrary.cs", "$PSScriptRoot/CombineBallStubs.cs", "$PSScriptRoot/CombineBallFixture.cs" (Join-Path $Fixture 'Assets')
Copy-Item "$UnityProject/Assets/BundledAssets/GPhys/Icons/sprites/lgtning.png" $Fixture
Copy-Item "$UnityProject/ProjectSettings/ProjectVersion.txt" (Join-Path $Fixture 'ProjectSettings')
'{"dependencies":{"com.unity.modules.physics":"1.0.0","com.unity.modules.audio":"1.0.0","com.unity.modules.imageconversion":"1.0.0","com.unity.modules.particlesystem":"1.0.0"}}' |
    Set-Content (Join-Path $Fixture 'Packages/manifest.json')

$log = Join-Path $Fixture 'unity.log'
Write-Output "Fixture $Fixture"
$process = Start-Process $Unity -ArgumentList @('-batchmode', '-force-d3d11', '-projectPath', "`"$Fixture`"", '-executeMethod', 'CombineBallFixture.Begin', '-logFile', "`"$log`"") -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(240000)) { $process.Kill(); throw "Timed out. See $log" }
$result = Join-Path $Fixture 'result.txt'
if (!(Test-Path $result)) { Select-String 'error CS' $log | Select-Object -First 10 | ForEach-Object Line; throw "No result. See $log" }
$message = Get-Content -Raw $result
if ($message -notlike 'PASS*') { throw $message }
Write-Output $message
