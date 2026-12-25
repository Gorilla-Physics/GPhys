param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysWeaponNetworkingTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Abstracts/Singleton.cs'),
    (Join-Path $repo 'GPhys/PhysNetwork/PhysNetworking.Weapons.cs'),
    (Join-Path $repo 'GPhys/PhysNetwork/PhysNetworking.ExplosiveWeapons.cs'),
    (Join-Path $repo 'GPhys/PhysNetwork/PhysNetworking.PlayerGrabs.cs'),
    (Join-Path $repo 'GPhys/Types/Networking/PlayerGrabMessage.cs'),
    (Join-Path $repo 'GPhys/Types/Networking/WeaponNetworkMessage.cs'),
    (Join-Path $repo 'GPhys/Types/Networking/GPhysNetworkWS.cs'),
    (Join-Path $repo 'GPhys/Types/Networking/GPhysNetworkPlayer.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/GPhysHoldable.cs'),
    (Join-Path $PSScriptRoot 'WeaponNetworkingRegression.cs') -Destination (Join-Path $project.FullName 'Assets')
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
'{"dependencies":{"com.unity.modules.physics":"1.0.0","com.unity.modules.audio":"1.0.0"}}' | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$log = Join-Path $project.FullName 'weapon-networking.log'
$result = Join-Path $project.FullName 'weapon-networking-result.txt'
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project.FullName),
    '-executeMethod', 'WeaponNetworkingRegressionSetup.Run', '-logFile', ('"{0}"' -f $log), '-job-worker-count', '2'
) -WindowStyle Hidden -PassThru
Write-Output "Weapon networking test project $($project.FullName)"
Wait-Process -InputObject $editor -Timeout 180
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Select-String -LiteralPath $log -Pattern '^WEAPON_NETWORK_PASS' | ForEach-Object Line
