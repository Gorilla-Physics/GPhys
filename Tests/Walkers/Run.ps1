param(
    [ValidateSet('Strider', 'Hunter')]
    [string]$Creature = 'Strider',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ("GPhys$Creature-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
)


$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$editor = Join-Path $Fixture 'Assets/Editor'
$scripts = Join-Path $Fixture 'Assets/Scripts'
$settings = Join-Path $Fixture 'ProjectSettings'
$packages = Join-Path $Fixture 'Packages'
$output = Join-Path $Fixture 'WalkerOutput'
foreach ($directory in @($editor, $scripts, $settings, $packages, $output)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

foreach ($name in @('ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset',
        'TagManager.asset', 'NavMeshAreas.asset')) {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$name") -Destination $settings
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WalkerFixture.cs') -Destination $editor
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WalkerHost.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/LegIK.cs') -Destination $scripts

$prefab = @{ Strider = 'Strider_P'; Hunter = 'Hunter_P' }[$Creature]
$assets = & python -I (Join-Path $PSScriptRoot 'collect_deps.py') $UnityProject "BundledAssets/GPhys/Prefabs/$prefab.prefab" `
    'BundledAssets/GPhys/Renderer/URP-HighFidelity.asset' 'Settings/URP-Balanced.asset' 'Settings/URP-Performant.asset'
if ($LASTEXITCODE -ne 0) { throw 'Could not collect the prefab dependencies.' }
foreach ($relative in $assets) {
    $source = Join-Path $UnityProject $relative
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
    $destination = Join-Path $Fixture $relative
    New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $destination
    if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" }
}

$dependencies = [ordered]@{}
foreach ($name in @('ai', 'imageconversion', 'physics', 'animation', 'ui', 'imgui', 'terrain',
        'terrainphysics', 'jsonserialize', 'particlesystem', 'director', 'audio', 'subsystems', 'xr')) {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in @('ai.navigation', 'animation.rigging', 'burst', 'collections', 'mathematics', 'render-pipelines.core',
        'render-pipelines.universal-config', 'render-pipelines.universal', 'shadergraph', 'searcher')) {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" |
        Select-Object -First 1
    if (!$package) { throw "Unity package com.unity.$name is not cached in $UnityProject." }
    $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\', '/')
}
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $packages 'manifest.json')

$log = Join-Path $Fixture 'walker.log'
$arguments = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', 'WalkerFixture.Begin',
    '-walker', $Creature, '-logFile', ('"{0}"' -f $log))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
Wait-Process -InputObject $process -Timeout 1200
if ($process.ExitCode -ne 0) { throw "Unity exited with code $($process.ExitCode). See $log." }

$result = Join-Path $output 'result.txt'
if ((Get-Content -LiteralPath $result -Raw).Trim() -ne 'PASS') {
    throw "$Creature fixture failed. See $log and $result."
}

$ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
$frames = Join-Path (Join-Path $output 'frames') '%04d.jpg'
$movie = Join-Path $output ($Creature.ToLower() + '.mp4')
& $ffmpeg -y -hide_banner -loglevel error -framerate 20 -i $frames -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart $movie
if ($LASTEXITCODE -ne 0) { throw "FFmpeg could not export the $Creature fixture video." }
Get-Content -LiteralPath (Join-Path $output 'stats.txt')
Write-Output $movie
