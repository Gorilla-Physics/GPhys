# Blobulator regression: builds the gphys-paintblob shader bundle (GPhys/PaintBlob and GPhys/Ep3Blob), runs the
# geometry and stereo checks, renders a paint stream video and an Episode 3 blob video in play mode (Unity batch mode with a GPU, not -nographics) and encodes it with ffmpeg.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture,
    [int]$Frames = 180,
    [int]$Ep3Frames = 440,
    [switch]$NoBundleCopy,
    [switch]$Ep3Only,
    [switch]$ChecksOnly,
    [switch]$PortalChecksOnly
)

$ErrorActionPreference = 'Stop'
if (!$Fixture) {
    $testerFixtures = Join-Path $env:USERPROFILE 'GPhysUnityTester/Fixtures'
    $fixtureRoot = if (Test-Path -LiteralPath $testerFixtures -PathType Container) { $testerFixtures } else { $env:TEMP }
    $Fixture = Join-Path $fixtureRoot 'GPhysBlobulatorFixture'
}
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$assets = Join-Path $Fixture 'Assets'
$renderer = 'Assets/BundledAssets/GPhys/Renderer'
$shaders = Join-Path $Fixture 'Assets/BundledAssets/GPhys/Shaders'
$sources = Join-Path $assets 'GPhys'
foreach ($folder in $assets, $sources, $shaders, (Join-Path $Fixture $renderer), (Join-Path $Fixture 'Packages'), (Join-Path $Fixture 'ProjectSettings')) {
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
}
Get-ChildItem -LiteralPath $sources -Filter '*.cs' -File -Recurse | Remove-Item -Force
Copy-Item -Path (Join-Path $repo 'GPhys/Types/Blobulator/*.cs') -Destination $sources
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/VisualDisplacement.cs') -Destination $sources
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/PortalPose.cs') -Destination $sources
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/DecalProjection.cs'),
    (Join-Path $repo 'GPhys/Types/DecalMeshData.cs') -Destination $sources
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/PaintBlob.shader') -Destination $shaders
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/Ep3Blob.shader') -Destination $shaders
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/Ep3BlobArm.shader') -Destination $shaders
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/PaintMapDecal.shader') -Destination $shaders
Copy-Item -Path (Join-Path $PSScriptRoot '*.cs'), (Join-Path $PSScriptRoot '*.shader') -Destination $assets
Copy-Item -Path (Join-Path $UnityProject "$renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture $renderer)
foreach ($name in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$name") -Destination (Join-Path $Fixture 'ProjectSettings')
}
$graphics = Join-Path $Fixture 'ProjectSettings/GraphicsSettings.asset'
$settings = Get-Content -Raw -LiteralPath $graphics
$settings = $settings -replace '(?m)^(  m_LightmapStripping:) \d+', '$1 1'
$settings = $settings -replace '(?m)^(  m_LightmapKeep\w+:) \d+', '$1 1'
Set-Content -LiteralPath $graphics -Value $settings -NoNewline

$packages = [ordered]@{ 'com.unity.modules.xr' = '1.0.0'; 'com.unity.modules.assetbundle' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0'; 'com.unity.modules.particlesystem' = '1.0.0'; 'com.unity.modules.physics' = '1.0.0'; 'com.unity.modules.ai' = '1.0.0'; 'com.unity.modules.vr' = '1.0.0' }
foreach ($name in 'burst','collections','mathematics','render-pipelines.core','render-pipelines.universal-config',
        'render-pipelines.universal','rendering.light-transport','searcher','shadergraph','test-framework.performance',
        'xr.management','xr.mock-hmd') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" |
        Select-Object -First 1
    if (!$package) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{dependencies = $packages} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')

$output = Join-Path $Fixture 'BlobulatorOutput'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$log = Join-Path $Fixture "blob-$stamp.log"
$result = Join-Path $Fixture "blob-$stamp.txt"
$method = if ($PortalChecksOnly) { 'BlobulatorFixture.RunPortalChecks' } else { 'BlobulatorFixture.Run' }
$editorArgs = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', $method, '-logFile', ('"{0}"' -f $log), '-blobResult', ('"{0}"' -f $result),
    '-blobFrames', $Frames, '-ep3Frames', $Ep3Frames, '-ep3Only', ([int][bool]$Ep3Only), '-job-worker-count', '7')
$editorArgs += @('-blobChecksOnly', ([int][bool]$ChecksOnly))
$editor = Start-Process -FilePath $Unity -ArgumentList $editorArgs -WindowStyle Hidden -PassThru
Write-Output $log
Wait-Process -InputObject $editor -Timeout 1800
if (!(Test-Path -LiteralPath $result) -or (Get-Content -Raw -LiteralPath $result) -cne 'PASS') {
    if (Test-Path -LiteralPath $result) { Get-Content -LiteralPath $result | Write-Output }
    throw "Blobulator fixture failed. See $log"
}
if (!$NoBundleCopy -and !$Ep3Only -and !$PortalChecksOnly) {
    Copy-Item -LiteralPath (Join-Path $output 'gphys-paintblob') -Destination (Join-Path $repo 'GPhys/Shaders/gphys-paintblob')
}
if ($ChecksOnly -or $PortalChecksOnly) {
    Get-Content -LiteralPath (Join-Path $output 'report.txt') | Write-Output
    return
}

if (!(Test-Path -LiteralPath $Ffmpeg)) { throw "ffmpeg not found at $Ffmpeg" }
$video = Join-Path $output 'paintblob.mp4'
if (!$Ep3Only) {
& $Ffmpeg -hide_banner -loglevel error -y -framerate 30 -i (Join-Path $output 'frames/frame_%04d.png') `
    -c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -movflags +faststart $video
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $video)) { throw 'ffmpeg could not encode the blob video.' }
$frameCount = (Get-ChildItem -LiteralPath (Join-Path $output 'frames') -Filter 'frame_*.png').Count
if ($frameCount -ne $Frames) { throw "Expected $Frames frames, found $frameCount." }
}
$ep3Video = Join-Path $output 'ep3blob.mp4'
& $Ffmpeg -hide_banner -loglevel error -y -framerate 30 -i (Join-Path $output 'frames_ep3/frame_%04d.png') `
    -c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -movflags +faststart $ep3Video
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $ep3Video)) { throw 'ffmpeg could not encode the Ep3 blob video.' }
$ep3Count = (Get-ChildItem -LiteralPath (Join-Path $output 'frames_ep3') -Filter 'frame_*.png').Count
if ($ep3Count -ne $Ep3Frames) { throw "Expected $Ep3Frames Ep3 blob frames, found $ep3Count." }
Get-Content -LiteralPath (Join-Path $output 'report.txt') | Write-Output
Write-Output "Video: $video"
Write-Output "Ep3 blob video: $ep3Video"
Write-Output "Stereo: $(Join-Path $output 'paintblob-stereo.png')"
