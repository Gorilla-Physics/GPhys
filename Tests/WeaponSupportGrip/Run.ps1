param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$AssetBundle = 'C:\Users\Admin\GPhysUnity\Assets\StreamingAssets\gphys',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysWeaponSupportGripTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (-not (Test-Path -LiteralPath $AssetBundle -PathType Leaf)) { throw "GPhys bundle not found at $AssetBundle." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/WeaponSupportGrip.cs'), (Join-Path $repo 'GPhys/Types/OffHandLock.cs'),
    (Join-Path $PSScriptRoot 'WeaponSupportGripRegression.cs') -Destination (Join-Path $project.FullName 'Assets/Editor')
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
'{"dependencies":{"com.unity.modules.physics":"1.0.0","com.unity.modules.assetbundle":"1.0.0"}}' |
    Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$log = Join-Path $project.FullName 'weapon-support-grip.log'
$result = Join-Path $project.FullName 'weapon-support-grip-result.txt'
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project.FullName),
    '-executeMethod', 'WeaponSupportGripRegression.Run', '-logFile', ('"{0}"' -f $log),
    '-gripTestBundle', ('"{0}"' -f (Resolve-Path -LiteralPath $AssetBundle).Path), '-job-worker-count', '2'
) -WindowStyle Hidden -PassThru
Write-Output "Weapon support grip test project $($project.FullName)"
Wait-Process -InputObject $editor -Timeout 180
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Select-String -LiteralPath $log -Pattern '^WEAPON_GRIP_PASS' | ForEach-Object Line
