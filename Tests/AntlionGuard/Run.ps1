param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ("GPhysGuard-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$editor = Join-Path $Fixture 'Assets/Editor'
$scripts = Join-Path $Fixture 'Assets/Scripts'
$settings = Join-Path $Fixture 'ProjectSettings'
$packages = Join-Path $Fixture 'Packages'
foreach ($directory in @($editor, $scripts, $settings, $packages)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

foreach ($name in @('ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset',
        'TagManager.asset', 'NavMeshAreas.asset')) {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$name") -Destination $settings
}
Copy-Item -Path (Join-Path $PSScriptRoot "Guard*.cs") -Destination $editor
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "FixtureGame.cs") -Destination $scripts
foreach ($name in @("AntlionGuard", "AntlionGuardFootIK", "LegIK", "Ragdoll")) {
    Copy-Item -LiteralPath (Join-Path $repo "GPhys/Types/Objects/$name.cs") -Destination $scripts
}

$assets = & python -I (Join-Path $PSScriptRoot '../Walkers/collect_deps.py') $UnityProject "BundledAssets/GPhys/Prefabs/AntlionGuard_P.prefab" "BundledAssets/GPhys/Prefabs/AntlionGuardian_P.prefab" "BundledAssets/GPhys/Prefabs/Ragdolls/AntlionGuardRagdoll_P.prefab" "BundledAssets/GPhys/Materials/AntlionGrub/grubflare1.png" `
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

$sounds = 'Assets/BundledAssets/GPhys/Audio/Antlion/Guard'
New-Item -ItemType Directory -Path (Join-Path $Fixture $sounds) -Force | Out-Null
Copy-Item -Path (Join-Path $UnityProject "$sounds/*") -Destination (Join-Path $Fixture $sounds)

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

foreach ($test in 'GuardRegression', 'GuardianRegression', 'GuardRagdoll', 'GuardGait') {
$log = Join-Path $Fixture "$test.log"
$arguments = @('-batchmode', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', "$test.Run",
    '-logFile', ('"{0}"' -f $log))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
Wait-Process -InputObject $process -Timeout 1200
if ($process.ExitCode -ne 0) { throw "Unity exited with code $($process.ExitCode). See $log." }
if (!(Select-String -LiteralPath $log -Pattern 'GUARD PASS|GAIT DONE')) { throw "$test did not finish. See $log." }
Select-String -LiteralPath $log -Pattern 'GUARD PASS|GAIT DONE'
}
