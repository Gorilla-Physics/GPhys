param(
    [switch]$ChecksOnly,
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysZombiePlay')
)
$ErrorActionPreference = 'Stop'
if (!$ChecksOnly -and !(Test-Path -LiteralPath $Ffmpeg)) { throw "ffmpeg not found at $Ffmpeg" }
$g = 'Assets/BundledAssets/GPhys'
$assets = Join-Path $Fixture 'Assets'
if ([IO.Path]::GetFullPath($Fixture) -eq [IO.Path]::GetFullPath($UnityProject)) { throw 'Select an isolated test project.' }
$types = Join-Path $PSScriptRoot '../../../GPhys/Types'
foreach ($f in "$g/Models/hunter","$g/NPCs","$g/Renderer","$g/Animations","$g/Prefabs","$g/Audio/Mixer",'Assets/Editor','Packages','ProjectSettings') {
    New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $f) | Out-Null
}
foreach ($dir in 'NPCs/Zombie','Models/headcrab-reference','Animations/HeadcrabClassic','Animations/HeadcrabBlack','Audio/Headcrab') {
    Copy-Item -Recurse -Force -LiteralPath "$UnityProject/$g/$dir" -Destination (Split-Path "$Fixture/$g/$dir")
}
foreach ($key in 'Headcrab_P','SlowHeadcrab_P','PoisonHeadcrab_P') {
    Copy-Item "$UnityProject/$g/Prefabs/$key.prefab*" -Destination "$Fixture/$g/Prefabs" -Force
}
Copy-Item "$UnityProject/$g/Audio/Mixer/MainMixer.mixer*" -Destination "$Fixture/$g/Audio/Mixer" -Force
Copy-Item "$types/Studio/*.cs","$types/Choreo/*.cs","$types/Objects/Zombies/*.cs","$types/Objects/UHDBehaviour/GActor.cs","$types/Maps/Source/SourceScriptBody.cs",
    "$types/Objects/Headcrab.cs","$types/Objects/Ragdoll.cs","$types/Objects/Hint.cs","$PSScriptRoot/../../GoldSrcMaps/NoNodeWalk.cs","$PSScriptRoot/ZombieStubs.cs" -Destination $assets -Force
Copy-Item "$PSScriptRoot/../ZombieAssets.cs","$PSScriptRoot/ZombiePlay.cs" -Destination "$assets/Editor" -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Models/hunter/ministrider_shader.*"), (Join-Path $UnityProject "$g/Models/hunter/MinistriderRealtimeLighting.hlsl*") -Destination (Join-Path $Fixture "$g/Models/hunter") -Force
Copy-Item -Path (Join-Path $UnityProject "$g/Renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture "$g/Renderer") -Force
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$packages = [ordered]@{ 'com.unity.modules.assetbundle' = '1.0.0'; 'com.unity.modules.ai' = '1.0.0'; 'com.unity.modules.animation' = '1.0.0'; 'com.unity.modules.physics' = '1.0.0'; 'com.unity.modules.audio' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0'; 'com.unity.modules.particlesystem' = '1.0.0' }
foreach ($name in 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'searcher', 'shadergraph') {
    $pkg = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$pkg) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $pkg.FullName.Replace('\', '/')
}
@{ dependencies = $packages } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')
$log = Join-Path $Fixture 'play.log'
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'ZombiePlay.Run', $(if ($ChecksOnly) {'-checksOnly'} else {'-recordZombies'}), '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 1200


if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'PASS zombie play tests' -Quiet)) { throw "Zombie tests failed. See $log" }
Get-Content "$Fixture/results.txt"
if ($ChecksOnly) { return }

$videos = Join-Path $PSScriptRoot 'Videos'
New-Item -ItemType Directory -Force -Path $videos | Out-Null
function Get-SubtitleTime([int]$Frame) {
    [TimeSpan]::FromSeconds($Frame / 30.0).ToString('h\:mm\:ss\.ff')
}
$names = [ordered]@{ZombieClassic='Classic'; ZombieClassicTorso='Classic torso'; ZombiePoison='Poison'; ZombieFast='Fast'; ZombieFastTorso='Fast torso'; Zombine='Zombine'}
foreach ($key in $names.Keys) {
    Push-Location "$Fixture/PlayFrames/$key"
    try {
        $count = [int](Get-Content count.txt -Raw)
        $events = @(Get-Content events.txt)
        $overlay = @"
[Script Info]
ScriptType: v4.00+
PlayResX: 960
PlayResY: 540
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Title,Segoe UI,28,&H00FFF3D7,&H0,&H001C110B,&H0,-1,0,0,0,100,100,0,0,1,1,0,7,20,20,10,1
Style: Data,Consolas,20,&H00FFFFFF,&H0,&H001C110B,&H0,0,0,0,0,100,100,0,0,1,1,0,9,20,20,15,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
Dialogue: 0,0:00:00.00,$(Get-SubtitleTime $count),Title,,0,0,0,,$($names[$key])
"@
        $overlay | Set-Content overlay.ass -Encoding UTF8

        for ($i=0; $i -lt $events.Count; $i++) {
            $start,$state,$hits,$damage,$crabs = $events[$i].Split('|')
            $end = if ($i+1 -lt $events.Count) { $events[$i+1].Split('|')[0] } else { $count }
            $timing = "$(Get-SubtitleTime $start),$(Get-SubtitleTime $end)"
            "Dialogue: 0,$timing,Data,,0,0,0,,Hits $hits    Damage $damage    Headcrabs $crabs" | Add-Content overlay.ass -Encoding UTF8
            "Dialogue: 0,$timing,Data,,0,0,0,,{\an1}$state" | Add-Content overlay.ass -Encoding UTF8
        }
        $file = "$videos/$key.mp4"
        & $Ffmpeg -y -loglevel error -framerate 30 -i 'f%05d.jpg' -frames:v $count -vf 'drawbox=w=iw:h=48:color=0x0b1521@0.85:t=fill,drawbox=y=ih-48:w=iw:h=48:color=0x0b1521@0.85:t=fill,ass=overlay.ass' -c:v libx264 -pix_fmt yuv420p -crf 18 -movflags +faststart $file
        if ($LASTEXITCODE) { throw "Could not encode $key" }
        & $Ffmpeg -v error -xerror -i $file -f null -
        if ($LASTEXITCODE) { throw "Could not decode $key" }
    } finally { Pop-Location }
}
Copy-Item "$Fixture/results.txt" "$videos/results.txt" -Force
