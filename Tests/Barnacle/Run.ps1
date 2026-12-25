param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [switch]$Apply,
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysBarnacleFixture')
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Ffmpeg)) { throw "ffmpeg not found at $Ffmpeg" }
$g = 'Assets/BundledAssets/GPhys'
$assets = Join-Path $Fixture 'Assets'
$root = Join-Path $Fixture $g
if ([IO.Path]::GetFullPath($Fixture) -eq [IO.Path]::GetFullPath($UnityProject)) { throw 'Use a separate fixture project.' }
foreach ($folder in 'Models/hunter','Models/Barnacle','Models/HL2Props/Gibs','Audio/Barnacle','Animations/Barnacle','Renderer','Prefabs') {
    New-Item -ItemType Directory -Force -Path "$root/$folder" | Out-Null
}
foreach ($folder in 'Assets/Editor','Packages','ProjectSettings') {
    New-Item -ItemType Directory -Force -Path "$Fixture/$folder" | Out-Null
}
foreach ($pattern in 'Models/Barnacle/*','Models/HL2Props/Gibs/hgibs*','Models/HL2Props/Gibs/rib.*',
        'Models/HL2Props/Gibs/scapula*','Models/HL2Props/Gibs/spine*','Models/HL2Props/Gibs/skull1*',
        'Audio/Barnacle/*.wav.meta','Prefabs/Barnacle_P.prefab*') {
    foreach ($item in Get-ChildItem -Path "$UnityProject/$g/$pattern" -File -ErrorAction SilentlyContinue) {
        $dest = Join-Path $root (Split-Path $pattern)
        if (!(Test-Path -LiteralPath (Join-Path $dest $item.Name))) {
            Copy-Item -LiteralPath $item.FullName -Destination $dest
        }
    }
}
Push-Location $Fixture
try {
    foreach ($script in 'bn_extract', 'bn_flat', 'bn_gibs') {
        & python -B "$PSScriptRoot/$script.py"
        if ($LASTEXITCODE) { throw "Failed to run $script" }
    }
} finally { Pop-Location }
Copy-Item "$Fixture/out/*.png" -Destination "$root/Models/Barnacle" -Force
Copy-Item "$Fixture/out/gibs/*.obj","$Fixture/out/gibs/*.png" -Destination "$root/Models/HL2Props/Gibs" -Force
Copy-Item "$UnityProject/$g/Audio/Barnacle/*.wav" -Destination "$root/Audio/Barnacle" -Force
Copy-Item "$PSScriptRoot/../../GPhys/Types/Objects/Barnacle.cs","$PSScriptRoot/BarnacleStubs.cs" -Destination $assets -Force
Copy-Item "$PSScriptRoot/BarnacleFixture.cs","$PSScriptRoot/BarnacleImporter.cs" -Destination "$assets/Editor" -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Models/hunter/ministrider_shader.*"), (Join-Path $UnityProject "$g/Models/hunter/MinistriderRealtimeLighting.hlsl*") -Destination (Join-Path $Fixture "$g/Models/hunter") -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture "$g/Renderer") -Force
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$packages = [ordered]@{ 'com.unity.modules.ai' = '1.0.0'; 'com.unity.modules.animation' = '1.0.0'; 'com.unity.modules.physics' = '1.0.0'; 'com.unity.modules.audio' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0' }
foreach ($name in 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'searcher', 'shadergraph') {
    $pkg = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$pkg) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $pkg.FullName.Replace('\', '/')
}
@{ dependencies = $packages } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')
$log = Join-Path $Fixture 'barnacle.log'
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'BarnacleFixture.Run', '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 1200
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Barnacle fixture passed' -Quiet)) {
    throw "Barnacle check failed. See $log"
}
$videos = Join-Path $PSScriptRoot 'Videos'
New-Item -ItemType Directory -Force -Path $videos | Out-Null
$count = [int](Get-Content "$Fixture/frames.txt")
if ($count -lt 1) { throw 'No frames captured.' }
& $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/Frames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 18 "$videos/Barnacle.mp4"
if ($LASTEXITCODE) { throw 'Barnacle video encoding failed.' }
if ($Apply) {
    $paths = Get-Content "$Fixture/barnacle-files.txt"
    foreach ($path in $paths) {
        if (!$path.StartsWith("$g/") -or $path.Contains('..')) { throw "Invalid asset path $path" }
        $relative = $path.Substring($g.Length + 1)
        if ($relative -cnotmatch '^(Models/Barnacle/[^/]+|Models/HL2Props/Gibs/(hgibs|rib|spine|skull1|scapula)[^/]*|Audio/Barnacle/[^/]+\.wav|Animations/Barnacle/barnacle_[^/]+\.anim|Prefabs/Barnacle_P\.prefab)$') {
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
        foreach ($suffix in '.meta','') {
            $src = "$Fixture/$path$suffix"
            $file = "$dest$suffix"
            if (!(Test-Path -LiteralPath $file) -or (Get-FileHash $src).Hash -ne (Get-FileHash $file).Hash) {
                Copy-Item -LiteralPath $src -Destination $file -Force
            }
        }
    }
    Write-Output "Applied $($paths.Count) verified assets to $UnityProject"
}
Write-Output 'PASS'
