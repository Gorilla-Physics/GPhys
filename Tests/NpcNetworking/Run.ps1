param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysNpcNetworkingTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/PhysNetwork/PhysNetworking.NpcPose.cs'),
    (Join-Path $repo 'GPhys/PhysNetwork/PhysNetworking.ObjectUpdates.cs'),
    (Join-Path $PSScriptRoot 'NpcPoseRegression.cs') -Destination (Join-Path $project.FullName 'Assets')
'{"dependencies":{"com.unity.modules.animation":"1.0.0"}}' | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')
$log = Join-Path $project.FullName 'test.log'
Write-Output "Testing NPC snapshots in $ProjectPath"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-nographics', '-quit', '-projectPath', ('"{0}"' -f $ProjectPath),
    '-executeMethod', 'GPhys.PhysNetwork.PhysNetworking.TestSnapshots', '-logFile', ('"{0}"' -f $log)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 180
if ($editor.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'NPC_SNAPSHOTS_PASS')) {
    throw "NPC networking regression failed. See $log."
}
Write-Output 'NPC_SNAPSHOTS_PASS'
