param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Harmony,
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysDecalTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $Harmony) {
    $core = & dotnet msbuild (Join-Path $repo 'GPhys/GPhys.csproj') -getProperty:BepInExAssemblyPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the GPhys Harmony assembly.' }
    $Harmony = Join-Path $core '0Harmony.dll'
}
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (-not (Test-Path -LiteralPath $Harmony -PathType Leaf)) { throw "Harmony not found at $Harmony." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Assets/Plugins', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/DecalSystem.cs'),
    (Join-Path $repo 'GPhys/Types/GPBDecal.cs'),
    (Join-Path $repo 'GPhys/Types/BulletDecals.cs'),
    (Join-Path $PSScriptRoot 'BulletDecalFixtureGame.cs'),
    (Join-Path $repo 'GPhys/Types/DecalMeshData.cs'),
    (Join-Path $repo 'GPhys/Types/DecalProjection.cs'),
    (Join-Path $repo 'GPhys/Types/RealtimeDecalProjector.cs'),
    (Join-Path $repo 'GPhys/Types/Patches/DecalMeshUploadPatch.cs'),
    (Join-Path $PSScriptRoot 'DecalRegression.cs') -Destination $assets
$decalSource = Join-Path $assets 'DecalSystem.cs'
$standaloneSource = [IO.File]::ReadAllText($decalSource).Replace('using UnityEngine.Rendering;', ('using UnityEngine.Rendering;' + [Environment]::NewLine + 'using static DecalFixtureAssets;'))
[IO.File]::WriteAllText($decalSource, $standaloneSource)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DecalTestPlayer.cs') -Destination (Join-Path $assets 'Editor')
$plugins = Join-Path $assets 'Plugins'
Copy-Item -LiteralPath $Harmony -Destination (Join-Path $plugins '0Harmony.dll')
Get-ChildItem -LiteralPath (Split-Path -Parent $Harmony) -Filter '*.dll' |
    Where-Object Name -match '^(MonoMod\..*|Mono\.Cecil.*)\.dll$' |
    Copy-Item -Destination $plugins
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{
    dependencies = @{
        'com.unity.modules.animation' = '1.0.0'
        'com.unity.modules.assetbundle' = '1.0.0'
        'com.unity.modules.physics' = '1.0.0'
        'com.unity.modules.terrain' = '1.0.0'
        'com.unity.modules.terrainphysics' = '1.0.0'
    }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$buildLog = Join-Path $project.FullName 'build.log'
$playerLog = Join-Path $project.FullName 'player.log'
$result = Join-Path $project.FullName 'result.txt'
Write-Output "Decal test project $($project.FullName)"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-projectPath', ('"{0}"' -f $project.FullName), '-executeMethod', 'DecalTestPlayer.Build', '-logFile', ('"{0}"' -f $buildLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 300
if ($editor.ExitCode -ne 0) { throw "Decal test player build failed. See $buildLog." }

$player = Start-Process -FilePath (Join-Path $project.FullName 'Player/DecalRegression.exe') -ArgumentList @(
    '-batchmode', '-force-d3d11', '-decalTestResult', ('"{0}"' -f $result), '-logFile', ('"{0}"' -f $playerLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $player -Timeout 90
if (-not (Test-Path -LiteralPath $result)) { throw "The decal player did not report a result. See $playerLog." }
$message = Get-Content -Raw -LiteralPath $result -ErrorAction Stop
if ($player.ExitCode -ne 0 -or $message -notlike 'PASS *') { throw "$message See $playerLog." }
Write-Output $message
