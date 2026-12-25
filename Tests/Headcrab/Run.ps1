# Films every headcrab (classic, poison, fast, baby) in an isolated Unity project: each animation state on a slow
# orbit, using the real prefabs, controllers, baked clips and ministrider_shader materials. Fails if a state is missing
# or a body renderer isn't on ministrider_shader. Videos land in Tests/Headcrab/Videos/<crab>.mp4.
# Works while the real editor is open: it only copies assets out of the Unity project.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysHeadcrabFixture')
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Ffmpeg)) { throw "ffmpeg not found at $Ffmpeg" }
$g = 'Assets/BundledAssets/GPhys'
$assets = Join-Path $Fixture 'Assets'
foreach ($f in "$g/Models/hunter", "$g/Animations", "$g/Prefabs", "$g/Renderer", "$g/Audio/Mixer", 'Assets/Editor', 'Packages', 'ProjectSettings') {
    New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $f) | Out-Null
}
$copies = @(
    "$g/Models/headcrab-reference", "$g/Models/black-mesa-baby-headcrab-rig",
    "$g/Animations/HeadcrabClassic", "$g/Animations/HeadcrabBlack"
)
foreach ($c in $copies) {
    $dst = Join-Path $Fixture $c
    if (Test-Path -LiteralPath $dst) { Remove-Item -Recurse -Force -LiteralPath $dst }
    Copy-Item -Recurse -LiteralPath (Join-Path $UnityProject $c) -Destination $dst
}
foreach ($c in "$g/Animations/HeadcrabClassic.meta", "$g/Animations/HeadcrabBlack.meta") {
    $src = Join-Path $UnityProject $c; if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $Fixture $c) -Force }
}
foreach ($p in 'Headcrab_P', 'SlowHeadcrab_P', 'PoisonHeadcrab_P', 'BabyHeadcrab_P') {
    Copy-Item -Path (Join-Path $UnityProject "$g/Prefabs/$p.prefab*") -Destination (Join-Path $Fixture "$g/Prefabs") -Force
}
Copy-Item -Path (Join-Path $UnityProject "$g/Audio/Mixer/MainMixer.mixer*") -Destination (Join-Path $Fixture "$g/Audio/Mixer") -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Models/hunter/ministrider_shader.*"), (Join-Path $UnityProject "$g/Models/hunter/MinistriderRealtimeLighting.hlsl*") -Destination (Join-Path $Fixture "$g/Models/hunter") -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture "$g/Renderer") -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'HeadcrabVideoFixture.cs') -Destination (Join-Path $assets 'Editor') -Force
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$packages = [ordered]@{ 'com.unity.modules.animation' = '1.0.0'; 'com.unity.modules.physics' = '1.0.0'; 'com.unity.modules.audio' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0' }
foreach ($name in 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'searcher', 'shadergraph') {
    $pkg = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$pkg) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $pkg.FullName.Replace('\', '/')
}
@{ dependencies = $packages } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$log = Join-Path $Fixture "headcrab-$stamp.log"
$result = Join-Path $Fixture "headcrab-$stamp.txt"
$frames = Join-Path $Fixture 'Frames'
if (Test-Path -LiteralPath $frames) { Remove-Item -Recurse -Force -LiteralPath $frames }
Write-Output "log: $log"
$p = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'HeadcrabVideoFixture.Run', '-logFile', ('"{0}"' -f $log), '-hcOut', ('"{0}"' -f $frames), '-hcResult', ('"{0}"' -f $result))
Wait-Process -InputObject $p -Timeout 2400
$verdict = if (Test-Path -LiteralPath $result) { Get-Content -Raw -LiteralPath $result } else { 'no result file' }

$videos = Join-Path $PSScriptRoot 'Videos'
New-Item -ItemType Directory -Force -Path $videos | Out-Null
foreach ($d in Get-ChildItem -LiteralPath $frames -Directory -ErrorAction SilentlyContinue) {
    $out = Join-Path $videos "$($d.Name).mp4"
    & $Ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $d.FullName 'f%05d.png') -c:v libx264 -pix_fmt yuv420p -crf 18 $out
    Copy-Item -LiteralPath (Join-Path $d.FullName 'segments.txt') -Destination (Join-Path $videos "$($d.Name)-segments.txt") -Force
    Write-Output "video: $out"
}
if ($verdict -cne 'PASS') { throw "headcrab fixture failed:`n$verdict`nSee $log" }
Write-Output 'PASS'
