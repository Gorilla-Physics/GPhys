param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysZombieFixture')
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Ffmpeg)) { throw "ffmpeg not found at $Ffmpeg" }
$g = 'Assets/BundledAssets/GPhys'
$assets = Join-Path $Fixture 'Assets'
foreach ($f in "$g/Models/hunter", "$g/NPCs", "$g/Renderer", 'Assets/Editor', 'Packages', 'ProjectSettings') {
    New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $f) | Out-Null
}
Copy-Item -Recurse -Force -LiteralPath (Join-Path $UnityProject "$g/NPCs/Zombie") -Destination (Join-Path $Fixture "$g/NPCs")
Copy-Item -LiteralPath "$PSScriptRoot/../../GPhys/Types/Objects/Zombies/ZombieHitTest.cs" -Destination $assets -Force
foreach ($name in 'StudioModel', 'StudioAnimator', 'StudioPose', 'StudioAnimLibrary') {
    Copy-Item -LiteralPath "$PSScriptRoot/../../GPhys/Types/Studio/$name.cs" -Destination $assets -Force
}
foreach ($name in 'FlexRules', 'SourceTables', 'Curves') {
    Copy-Item -LiteralPath "$PSScriptRoot/../../GPhys/Types/Choreo/$name.cs" -Destination $assets -Force
}
Copy-Item -LiteralPath "$PSScriptRoot/../../GPhys/Types/Choreo/SentenceData.cs" -Destination $assets -Force
'public static class Log { public static void Warn(string message) => UnityEngine.Debug.LogWarning(message); }' | Set-Content "$assets/Log.cs"
Copy-Item -Path "$PSScriptRoot/*.cs" -Destination "$assets/Editor" -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Models/hunter/ministrider_shader.*"), (Join-Path $UnityProject "$g/Models/hunter/MinistriderRealtimeLighting.hlsl*") -Destination (Join-Path $Fixture "$g/Models/hunter") -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture "$g/Renderer") -Force
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$packages = [ordered]@{ 'com.unity.modules.assetbundle' = '1.0.0'; 'com.unity.modules.animation' = '1.0.0'; 'com.unity.modules.physics' = '1.0.0'; 'com.unity.modules.audio' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0' }
foreach ($name in 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'searcher', 'shadergraph') {
    $pkg = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$pkg) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $pkg.FullName.Replace('\', '/')
}
@{ dependencies = $packages } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')
$log = Join-Path $Fixture 'zombies.log'
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'ZombieFixture.Run', '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 1200
if ($process.ExitCode -ne 0) { throw "Zombie check failed. See $log" }

$videos = Join-Path $PSScriptRoot 'Videos'
New-Item -ItemType Directory -Force -Path $videos | Out-Null
foreach ($key in 'ZombieClassic','ZombieClassicTorso','ZombiePoison','ZombieFast','ZombieFastTorso') {
    $dir = Join-Path $Fixture "Frames/$key"
    $count = [int](Get-Content "$dir/count.txt")
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$dir/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 18 "$videos/$key.mp4"
    if ($LASTEXITCODE) { throw "Encoding failed for $key" }
}
Write-Output 'PASS'
