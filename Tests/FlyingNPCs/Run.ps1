param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ('GPhysFlying-' + (Get-Date -Format yyyyMMdd-HHmmss-fff)))
)

$ErrorActionPreference = 'Stop'
foreach ($folder in 'Assets/Fixture','Assets/Settings','Assets/BundledAssets/GPhys/Renderer','Packages','ProjectSettings','Capture') {
    New-Item -ItemType Directory -Path (Join-Path $Fixture $folder) -Force | Out-Null
}

$modules = @{}
foreach ($name in 'ai','animation','assetbundle','audio','imageconversion','imgui','particlesystem','physics','ui','xr') {
    $modules["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'inputsystem','render-pipelines.universal','render-pipelines.universal-config','render-pipelines.core','shadergraph','searcher','burst','collections','mathematics','ugui','rendering.light-transport','test-framework.performance') {
    $package = Get-ChildItem (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$package) { throw "Missing cached package $name" }
    $modules["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{ dependencies = $modules } | ConvertTo-Json | Set-Content (Join-Path $Fixture 'Packages/manifest.json')
foreach ($name in 'ProjectVersion.txt','ProjectSettings.asset','GraphicsSettings.asset') {
    Copy-Item (Join-Path $UnityProject "ProjectSettings/$name") (Join-Path $Fixture 'ProjectSettings')
}
Copy-Item (Join-Path $UnityProject 'Assets/Settings/*') (Join-Path $Fixture 'Assets/Settings')
Copy-Item (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity*') (Join-Path $Fixture 'Assets/BundledAssets/GPhys/Renderer')
Copy-Item (Join-Path $PSScriptRoot '*.cs') (Join-Path $Fixture 'Assets/Fixture')
Set-Content (Join-Path $Fixture 'bundle-path.txt') (Join-Path $UnityProject 'Assets/StreamingAssets/gphys')

$log = Join-Path $Fixture 'flying.log'
Write-Output "Fixture $Fixture"
$process = Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-force-d3d11','-projectPath',('"{0}"' -f $Fixture),'-executeMethod','FlyingVideo.Begin','-logFile',('"{0}"' -f $log)) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $process -Timeout 600
$result = Join-Path $Fixture 'Capture/result.txt'
if (!(Test-Path $result)) { throw "Flying fixture failed. See $log" }
Get-Content $result

$video = Join-Path $Fixture 'Capture/flying-npcs.mp4'
Push-Location (Join-Path $Fixture 'Capture')
try {
    & ffmpeg -hide_banner -loglevel error -y -framerate 30 -i '%05d.jpg' -i 'audio.wav' -vf 'subtitles=captions.srt:force_style=FontSize=14' -c:v libx264 -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k -shortest -movflags +faststart $video
    if ($LASTEXITCODE -ne 0) { throw 'Video export failed.' }
} finally { Pop-Location }
Write-Output $video
if ($process.ExitCode -ne 0) { throw "Flying fixture reported failures (exit $($process.ExitCode))." }
