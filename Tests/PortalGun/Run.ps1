param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysPortalGun'),
    # the folder with out/, tex/ and portal1/ in it. builds the prefabs from that, without it they come from the unity project.
    [string]$Gun,
    # just write both hands' shapes here, for fit_grip.py.
    [string]$Hands
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$g = 'BundledAssets/GPhys'
foreach ($d in 'Assets/Editor', 'Assets/Scripts', 'ProjectSettings', 'Packages') { New-Item -ItemType Directory -Force -Path (Join-Path $Fixture $d) | Out-Null }
foreach ($n in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset', 'TagManager.asset', 'DynamicsManager.asset', 'TimeManager.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$n") -Destination (Join-Path $Fixture 'ProjectSettings') -Force
}
$wanted = @("$g/Prefabs/Portal_P.prefab", "$g/Prefabs/Orange_Portal_P.prefab", 'GorillaTag/Prefabs/Gorilla Player Networked.prefab',
    "$g/Renderer/URP-HighFidelity.asset", 'Settings/URP-Balanced.asset', 'Settings/URP-Performant.asset')
if (!$Gun) {
    $wanted += "$g/Prefabs/PortalGun_P.prefab", "$g/Prefabs/PortalGunBlue_P.prefab", "$g/Prefabs/PortalGunOrange_P.prefab"
    $wanted += Get-ChildItem -LiteralPath (Join-Path $UnityProject "Assets/$g/Audio/PortalGun") -Filter *.wav | ForEach-Object { "$g/Audio/PortalGun/$($_.Name)" }
}
$assets = & python -I (Join-Path $PSScriptRoot '../Walkers/collect_deps.py') $UnityProject @wanted
if ($LASTEXITCODE -ne 0) { throw 'Could not collect the prefab dependencies.' }
foreach ($relative in $assets) {
    $source = Join-Path $UnityProject $relative
    if ($relative -match '\.cs$' -or !(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
    $destination = Join-Path $Fixture $relative
    New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $destination -Force
    if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" -Force }
}
$dependencies = [ordered]@{}
foreach ($name in 'ai', 'imageconversion', 'physics', 'animation', 'ui', 'imgui', 'terrain', 'terrainphysics', 'jsonserialize', 'particlesystem', 'director', 'audio', 'subsystems', 'xr', 'vr') {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'burst', 'collections', 'mathematics', 'render-pipelines.core', 'render-pipelines.universal-config',
        'render-pipelines.universal', 'rendering.light-transport', 'shadergraph', 'searcher', 'inputsystem') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if ($package) { $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\', '/') }
}
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')
Set-Content -LiteralPath (Join-Path $Fixture 'Assets/csc.rsp') -Value '-langversion:10'

$types = "$repo/GPhys/Types"
Copy-Item -Force -Destination (Join-Path $Fixture 'Assets/Scripts') -Path "$types/Objects/PortalGun.cs", "$types/Objects/PortalObject.cs", "$types/Objects/GPhysHoldable.cs",
    "$types/PortalPlacement.cs", "$types/GunPortal.cs", "$types/PortalShot.cs", "$types/LeftHeldGrip.cs", "$types/Portal.cs", "$types/PortalPose.cs",
    "$types/PortalPlayerTransit.cs", "$types/PortalRigPreview.cs", "$types/MirrorReflection.cs", "$types/PlayerPropCarry.cs", "$types/WeaponSupportGrip.cs",
    "$types/HandPoser.cs", "$types/Networking/WeaponNetworkMessage.cs", "$repo/GPhys/Plugin/Spawning/Plugin.PortalGun.cs", "$PSScriptRoot/PortalGunStubs.cs"
Copy-Item -Force -Destination (Join-Path $Fixture 'Assets/Editor') -Path "$PSScriptRoot/ImportPortalGun.cs", "$PSScriptRoot/PortalGunFixture.cs"

$env:GPHYS_PORTALGUN = if ($Gun) { (Resolve-Path -LiteralPath $Gun).Path } else { '' }
$env:GPHYS_HANDS = $Hands
$log = Join-Path $Fixture 'portalgun.log'
$result = Join-Path $Fixture 'portalgun-report.txt'
Remove-Item -LiteralPath $result, $log -ErrorAction SilentlyContinue
$editor = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'PortalGunFixture.Run', '-logFile', ('"{0}"' -f $log), '-job-worker-count', '2')
Write-Output "Portal gun fixture $Fixture, unity $($editor.Id)"
Wait-Process -InputObject $editor -Timeout 1500 -ErrorAction SilentlyContinue
if (!$editor.HasExited) { Stop-Process -Id $editor.Id -Force; throw "Took too long. See $log" }
$compile = Select-String -LiteralPath $log -Pattern 'error CS\d+' | ForEach-Object Line | Select-Object -Unique -First 20
if ($compile) { $compile; throw "Didn't compile. See $log" }
if ($Hands -and (Test-Path -LiteralPath $Hands)) { return }
if (!(Test-Path -LiteralPath $result)) { throw "No report. See $log" }
Get-Content -LiteralPath $result
if ((Get-Content -LiteralPath $result -Tail 1) -ne 'PASS') { throw "Portal gun fixture failed. See $log" }
