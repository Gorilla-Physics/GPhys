param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ('GPhysPropTools-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')))
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$runtime = Join-Path $Fixture 'Assets/PropTools'
$renderer = 'Assets/BundledAssets/GPhys/Renderer'
foreach ($folder in $runtime, (Join-Path $Fixture $renderer), (Join-Path $Fixture 'Assets/Settings'),
        (Join-Path $Fixture 'Packages'), (Join-Path $Fixture 'ProjectSettings')) {
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PropToolsFixture.cs'), (Join-Path $PSScriptRoot 'PropRidingFixture.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/PhysicObject.Riding.cs'), (Join-Path $repo 'GPhys/Types/Objects/ToolGunControls.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/PropJoint.cs'), (Join-Path $repo 'GPhys/Types/Objects/Grapple.cs'),
    (Join-Path $repo 'GPhys/Types/Rope.cs') -Destination $runtime
Copy-Item -Path (Join-Path $UnityProject "$renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture $renderer)
Copy-Item -Path (Join-Path $UnityProject 'Assets/Settings/*') -Destination (Join-Path $Fixture 'Assets/Settings')
foreach ($name in 'ProjectVersion.txt','ProjectSettings.asset','GraphicsSettings.asset','QualitySettings.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$name") -Destination (Join-Path $Fixture 'ProjectSettings')
}
$assets = 'Assets/BundledAssets/GPhys'
foreach ($file in 'Models/hunter/ministrider_shader.shadergraph', 'Prefabs/ToolGun_P.prefab',
        'Materials/TextFont.asset', 'Materials/phsGunTexture 8.mat', 'Icons/Cable/RopeMat.mat',
        'Icons/Cable/rope.png', 'Icons/effects/GPhysSprite.shadergraph') {
    $relative = "$assets/$file"
    $directory = Split-Path (Join-Path $Fixture $relative)
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $UnityProject $relative),(Join-Path $UnityProject "$relative.meta") -Destination $directory
}
foreach ($dir in 'Assets/BundledAssets/GPhys/Models/toolgun', 'Assets/TextMesh Pro/Resources', 'Assets/TextMesh Pro/Shaders') {
    $destination = Join-Path $Fixture $dir
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item -Path (Join-Path $UnityProject "$dir/*") -Destination $destination -Recurse -Force
}
$clock = Join-Path $Fixture 'Assets/BundledAssets/Clock'
New-Item -ItemType Directory -Path $clock -Force | Out-Null
Copy-Item -Path (Join-Path $UnityProject 'Assets/BundledAssets/Clock/Jersey10-Regular.ttf*') -Destination $clock
$dependencies = [ordered]@{}
foreach ($name in 'ai','animation','assetbundle','imageconversion','physics','vehicles','jsonserialize','audio','ui','imgui','xr') {
    $dependencies["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'burst','collections','mathematics','render-pipelines.core','render-pipelines.universal-config',
        'render-pipelines.universal','rendering.light-transport','searcher','shadergraph','test-framework.performance','ugui','inputsystem') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" |
        Select-Object -First 1
    if (!$package) { throw "Unity package com.unity.$name is not cached." }
    $dependencies["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{dependencies = $dependencies} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')
$log = Join-Path $Fixture 'prop-tools.log'
$result = Join-Path $Fixture 'prop-tools-result.txt'
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', 'PropToolsFixture.Begin', '-logFile', ('"{0}"' -f $log)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 300
if ($editor.ExitCode -ne 0 -or !(Test-Path -LiteralPath $result) -or (Get-Content -LiteralPath $result -Raw) -ne 'PASS') {
    throw "Prop tools fixture failed. See $log"
}
Select-String -LiteralPath $log -Pattern '^PASS ' | ForEach-Object Line
