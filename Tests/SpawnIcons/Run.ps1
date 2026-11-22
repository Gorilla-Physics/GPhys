param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysSpawnIconTest-$([Guid]::NewGuid().ToString('N'))"),
    [string]$LiveIconUrl
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }
$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}

Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/ImageDownloadQueue.cs'),
    (Join-Path $repo 'GPhys/Types/SpawnMenuIcon.cs'),
    (Join-Path $PSScriptRoot 'SpawnIconRegression.cs') -Destination (Join-Path $project.FullName 'Assets')
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{
    dependencies = @{
        'com.unity.ugui' = '2.0.0'
        'com.unity.modules.imageconversion' = '1.0.0'
        'com.unity.modules.unitywebrequesttexture' = '1.0.0'
    }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$log = Join-Path $project.FullName 'spawn-icons.log'
$result = Join-Path $project.FullName 'spawn-icon-result.txt'
$arguments = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $project.FullName),
    '-executeMethod', 'SpawnIconRegressionSetup.Run', '-logFile', ('"{0}"' -f $log), '-job-worker-count', '2')
if ($LiveIconUrl) { $arguments += @('-liveSpawnIcon', ('"{0}"' -f $LiveIconUrl)) }
Write-Output "Spawn icon test project $($project.FullName)"
$editor = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 180
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Write-Output $message
