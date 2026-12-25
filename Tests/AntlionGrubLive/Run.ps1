param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysGrubLive'),
    [string]$Python = 'python',
    [switch]$Bake
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$g = 'Assets/BundledAssets/GPhys'
foreach ($d in 'Assets/Editor', 'Assets/LiveScripts', 'ProjectSettings', 'Packages') { New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $d) | Out-Null }
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset', 'NavMeshAreas.asset', 'DynamicsManager.asset', 'TimeManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
if (!(Test-Path -LiteralPath "$Fixture/$g/Models/HL2Props/AntlionGrub/Antlion_grub_squashed.mat")) {
    $assets = & python -I (Join-Path $PSScriptRoot '../Walkers/collect_deps.py') $UnityProject "BundledAssets/GPhys/Prefabs/AntlionGrub_P.prefab" BundledAssets/GPhys/Prefabs/RollerMine_P.prefab BundledAssets/GPhys/Prefabs/Antlion_P.prefab 'BundledAssets/GPhys/Models/HL2Props/AntlionGrub/Antlion_grub_squashed.mat' 'BundledAssets/GPhys/Models/HL2Props/AntlionGrub/grub_nugget_small.obj' 'BundledAssets/GPhys/Models/HL2Props/AntlionGrub/grub_nugget_medium.obj' 'BundledAssets/GPhys/Models/HL2Props/AntlionGrub/grub_nugget_large.obj' 'BundledAssets/GPhys/Materials/AntlionGrub/grubflare1.png' 'BundledAssets/GPhys/Icons/effects/rollermine_shock.mat' 'BundledAssets/GPhys/Icons/sprites/lgtningmat.mat' `
        'BundledAssets/GPhys/Prefabs/AntlionWorker_P.prefab' 'BundledAssets/GPhys/Prefabs/Ragdolls/AntlionRagdoll_P.prefab' 'BundledAssets/GPhys/Prefabs/AcidSpit_P.prefab' `
        'BundledAssets/GPhys/Renderer/URP-HighFidelity.asset' 'Settings/URP-Balanced.asset' 'Settings/URP-Performant.asset'
    if ($LASTEXITCODE -ne 0) { throw 'Could not collect the prefab dependencies.' }
    foreach ($relative in $assets) {
        $source = Join-Path $UnityProject $relative
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
        $destination = Join-Path $Fixture $relative
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $destination -Force
        if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" -Force }
    }
    New-Item -ItemType Directory -Force -Path "$Fixture/$g/Audio" | Out-Null
    foreach ($a in 'Antlion', 'RollerMine', 'AntlionGrub') {
        if (Test-Path -LiteralPath (Join-Path $UnityProject "$g/Audio/$a")) {
            Copy-Item -Recurse -Force -LiteralPath (Join-Path $UnityProject "$g/Audio/$a") -Destination "$Fixture/$g/Audio"
            Copy-Item -Force -LiteralPath (Join-Path $UnityProject "$g/Audio/$a.meta") -Destination "$Fixture/$g/Audio"
        }
    }
}
New-Item -ItemType Directory -Force "$Fixture/$g/Audio/Player/HEV" | Out-Null
Copy-Item -Force (Join-Path $UnityProject "$g/Audio/Player/HEV/smallmedkit1.wav*") "$Fixture/$g/Audio/Player/HEV"
$dependencies = [ordered]@{}
foreach ($name in 'ai', 'imageconversion', 'physics', 'animation', 'ui', 'imgui', 'terrain', 'terrainphysics', 'jsonserialize', 'particlesystem', 'director', 'audio', 'subsystems', 'xr') {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'ai.navigation', 'animation.rigging', 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'shadergraph', 'searcher') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if ($package) { $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\', '/') }
}
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')

$live = Join-Path $Fixture 'Assets/LiveScripts'
Set-Content -LiteralPath (Join-Path $Fixture "Assets/csc.rsp") -Value "-langversion:10`n-define:GRUB_LIVE"
Remove-Item "$live/Antlion.cs*", "$live/RollerMine.cs*" -ErrorAction SilentlyContinue # older runs copied these in, the grub needs neither
Copy-Item "$repo/GPhys/Types/Objects/AntlionGrub.cs", "$repo/GPhys/Types/Objects/Ragdoll.cs", "$repo/GPhys/Types/Objects/Beam.cs", "$repo/GPhys/Types/Objects/TempEntity.cs", "$repo/Tests/AntlionLive/AntlionLiveStubs.cs" -Destination $live -Force
Copy-Item "$PSScriptRoot/AntlionGrubLiveFixture.cs", "$PSScriptRoot/AntlionGrubRagdollBake.cs" -Destination "$Fixture/Assets/Editor" -Force
# the squashed ragdoll is baked here from Valve's model. copy the prefab and mesh (with their metas) into GPhysUnity by hand
$ragdoll = "$g/Prefabs/Ragdolls/AntlionGrubRagdoll_P.prefab"
if ($Bake -or !(Test-Path -LiteralPath "$Fixture/$ragdoll")) {
    & $Python (Join-Path $PSScriptRoot 'bake_squashed.py') "$Fixture/squashed.json"
    if ($LASTEXITCODE -ne 0) { throw "Couldn't read the squashed grub model." }
    $bakeLog = Join-Path $Fixture 'grub-bake.log'
    $baker = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
        '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', 'AntlionGrubRagdollBake.Bake', '-logFile', ('"{0}"' -f $bakeLog))
    Wait-Process -InputObject $baker -Timeout 1200
    Select-String -LiteralPath $bakeLog -Pattern 'error CS\d+', '\[grub bake\]' | Select-Object -First 10 | ForEach-Object { $_.Line }
    if (!(Select-String -LiteralPath $bakeLog -SimpleMatch 'bodies -> ' -Quiet)) { throw "The bake failed. See $bakeLog" }
}
$log = Join-Path $Fixture 'grub-live.log'
foreach ($f in 'live-report.txt', 'live-frames.txt', 'live-trace.txt') { Remove-Item -LiteralPath (Join-Path $Fixture $f) -ErrorAction SilentlyContinue }
$process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture), '-executeMethod', 'AntlionGrubLiveFixture.Run', '-logFile', ('"{0}"' -f $log))
Wait-Process -InputObject $process -Timeout 2400
$compile = Select-String -LiteralPath $log -Pattern 'error CS\d+' | Select-Object -First 10
if ($compile) { $compile | ForEach-Object { $_.Line }; throw "Live fixture didn't compile. See $log" }
if (Test-Path -LiteralPath "$Fixture/live-report.txt") { Get-Content "$Fixture/live-report.txt" }
Copy-Item -LiteralPath "$Fixture/live-trace.txt" -Destination (Join-Path $PSScriptRoot 'live-trace.txt') -Force -ErrorAction SilentlyContinue
$count = if (Test-Path -LiteralPath "$Fixture/live-frames.txt") { [int](Get-Content "$Fixture/live-frames.txt") } else { 0 }
if ($count -gt 0) {
    $videos = Join-Path $PSScriptRoot 'Videos'
    New-Item -ItemType Directory -Force -Path $videos | Out-Null
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/LiveFrames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 20 "$videos/AntlionGrubLive.mp4"
}
if (!(Select-String -LiteralPath $log -SimpleMatch 'Grub live fixture passed' -Quiet)) { throw "Grub live fixture failed. See $log" }
Write-Output 'PASS'
