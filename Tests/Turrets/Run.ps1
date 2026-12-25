param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [switch]$Apply,
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysTurretFixture'),
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe'
)
$ErrorActionPreference = 'Stop'
$g = 'Assets/BundledAssets/GPhys'
$npcs = 'FloorTurret', 'CeilingTurret', 'GroundTurret', 'CombineCamera'
if ([IO.Path]::GetFullPath($Fixture) -eq [IO.Path]::GetFullPath($UnityProject)) { throw 'Use a separate fixture project.' }
$root = Join-Path $Fixture $g
foreach ($folder in @('Models/hunter', 'Renderer', 'Prefabs') + ($npcs | ForEach-Object { "Models/$_"; "Materials/$_"; "Animations/$_" })) {
    New-Item -ItemType Directory -Force -Path "$root/$folder" | Out-Null
}
foreach ($folder in 'Assets/Editor', 'Packages', 'ProjectSettings') {
    New-Item -ItemType Directory -Force -Path "$Fixture/$folder" | Out-Null
}
foreach ($npc in $npcs) {
    foreach ($pattern in "Prefabs/${npc}_P.prefab*", "Models/$npc/*.meta", "Materials/$npc/*.meta", "Animations/$npc/*.meta") {
        foreach ($item in Get-ChildItem -Path "$UnityProject/$g/$pattern" -File -ErrorAction SilentlyContinue) {
            $dest = Join-Path $root (Split-Path $pattern)
            if (!(Test-Path -LiteralPath (Join-Path $dest $item.Name))) { Copy-Item -LiteralPath $item.FullName -Destination $dest }
        }
    }
}
New-Item -ItemType Directory -Force -Path "$root/Models/HL2Props/Gibs", "$root/Audio/FloorTurret", "$root/Audio/CombineCamera" | Out-Null
foreach ($pattern in 'Models/HL2Props/Gibs/floor_turret_gib*.meta', 'Models/HL2Props/Gibs/metal_gib*.meta', 'Models/HL2Props/Gibs/combine_gun002*.meta',
        'Audio/FloorTurret/*.wav.meta', 'Audio/CombineCamera/*.wav.meta') {
    foreach ($item in Get-ChildItem -Path "$UnityProject/$g/$pattern" -File -ErrorAction SilentlyContinue) {
        $dest = Join-Path $root (Split-Path $pattern)
        if (!(Test-Path -LiteralPath (Join-Path $dest $item.Name))) { Copy-Item -LiteralPath $item.FullName -Destination $dest }
    }
}
Push-Location $Fixture
try {
    & python -B "$PSScriptRoot/turret_extract.py"
    if ($LASTEXITCODE) { throw 'turret_extract.py failed' }
} finally { Pop-Location }
Copy-Item "$PSScriptRoot/TurretImporter.cs", "$PSScriptRoot/TurretFixture.cs" -Destination "$Fixture/Assets/Editor" -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Models/hunter/ministrider_shader.*"), (Join-Path $UnityProject "$g/Models/hunter/MinistriderRealtimeLighting.hlsl*") -Destination "$root/Models/hunter" -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Renderer/URP-HighFidelity*") -Destination "$root/Renderer" -Force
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
$log = Join-Path $Fixture 'turrets.log'
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'TurretFixture.Run', '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 1800
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Turret fixture passed' -Quiet)) {
    throw "Turret fixture failed. See $log"
}
$videos = Join-Path $PSScriptRoot 'Videos'
New-Item -ItemType Directory -Force -Path $videos | Out-Null
$count = [int](Get-Content "$Fixture/frames.txt")
if ($count -lt 1) { throw 'No frames captured.' }
& $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/Frames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 18 "$videos/Turrets.mp4"
if ($LASTEXITCODE) { throw 'Turret video encoding failed.' }
if ($Apply) {
    $paths = Get-Content "$Fixture/turret-files.txt"
    foreach ($path in $paths) {
        if (!$path.StartsWith("$g/") -or $path.Contains('..')) { throw "Invalid asset path $path" }
        $relative = $path.Substring($g.Length + 1)
        if ($relative -cnotmatch '^((Models|Materials|Animations)/(FloorTurret|CeilingTurret|GroundTurret|CombineCamera)/[^/]+|Prefabs/(FloorTurret|CeilingTurret|GroundTurret|CombineCamera)_P\.prefab|Models/HL2Props/Gibs/(floor_turret_gib\d|metal_gib\d|combine_gun002|metal_gibs)[^/]*|Audio/(FloorTurret|CombineCamera)/[^/]+\.wav)$') {
            throw "Unexpected asset in fixture: $path"
        }
        $meta = Get-Content "$Fixture/$path.meta"
        if ($meta -notcontains '  assetBundleName: gphys') { throw "No bundle tag for $path" }
        if (Test-Path -LiteralPath "$UnityProject/$path.meta") {
            $guid = $meta | Where-Object { $_ -match '^guid:' }
            if (!$guid -or (Get-Content "$UnityProject/$path.meta") -notcontains $guid) { throw "GUID conflict for $path" }
        }
    }
    foreach ($path in $paths) {
        $dest = Join-Path $UnityProject $path
        New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
        foreach ($suffix in '.meta', '') { Copy-Item -LiteralPath "$Fixture/$path$suffix" -Destination "$dest$suffix" -Force }
    }
    Write-Output "Applied $($paths.Count) verified assets to $UnityProject"
}
Write-Output "PASS (renders in $Fixture\Renders)"
