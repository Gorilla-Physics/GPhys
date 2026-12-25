param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture,
    [string]$Reference = (Join-Path $env:TEMP 'GPhys-GTUber-Upstream'),
    [switch]$Bundle,
    [switch]$Runtime,
    [string]$TestBundle
)

$ErrorActionPreference = 'Stop'
if (!$Fixture) {
    $testerFixtures = Join-Path $env:USERPROFILE 'GPhysUnityTester/Fixtures'
    $fixtureRoot = if (Test-Path -LiteralPath $testerFixtures -PathType Container) { $testerFixtures } else { $env:TEMP }
    $Fixture = Join-Path $fixtureRoot 'GPhysUberShaderFixture'
}
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$assets = Join-Path $Fixture 'Assets'
$referenceAssets = Join-Path $assets 'Reference'
$renderer = 'Assets/BundledAssets/GPhys/Renderer'
$hunter = 'Assets/BundledAssets/GPhys/Models/hunter'
foreach ($folder in $assets, $referenceAssets, (Join-Path $assets 'Plugins'), (Join-Path $Fixture $renderer), (Join-Path $Fixture $hunter),
    (Join-Path $Fixture 'Packages'), (Join-Path $Fixture 'ProjectSettings')) {
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
}
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Shaders/GTUberShader.shader'),
    (Join-Path $repo 'GPhys/Shaders/SourceSurface.shader'), (Join-Path $repo 'GPhys/Types/UberShaderReplacement.cs'),
    (Join-Path $repo 'GPhys/Types/RtxLighting.cs'),
    (Join-Path $PSScriptRoot 'UberShaderFixture.cs'), (Join-Path $PSScriptRoot 'UberShaderRuntimeCheck.cs'),
    (Join-Path $PSScriptRoot 'LightingFixtureBindings.cs') -Destination $assets
if (!(Test-Path -LiteralPath (Join-Path $Reference 'GTUberShader.shader'))) {
    New-Item -ItemType Directory -Force -Path $Reference | Out-Null
    $upstream = 'https://raw.githubusercontent.com/Another-Axiom/GT_CustomMapExample/ddf565e5b5e6fdae90d21e071588ac9a95a6d7fc/Assets/Shaders'
    foreach ($file in 'GTUberShader.shader','GTUberShader.BlendFuncs.hlsl','GTUberShader.CBuffer.hlsl',
        'GTUberShader.Common.hlsl','GTUberShader.Funcs.hlsl','GTUberShader.Globals.GameModes.hlsl','GTUberShader.Globals.hlsl',
        'GTUberShader.Pass.DepthOnly.hlsl','GTUberShader.Pass.Forward.hlsl','GTUberShader.Pass.Meta.hlsl',
        'GTUberShader.Pass.ShadowCaster.hlsl','MathUtils.Map.hlsl') {
        Invoke-WebRequest -UseBasicParsing -Uri "$upstream/$file" -OutFile (Join-Path $Reference $file)
    }
}
Copy-Item -Path (Join-Path $Reference '*.hlsl'), (Join-Path $Reference 'GTUberShader.shader') -Destination $referenceAssets
Copy-Item -Path (Join-Path $UnityProject "$renderer/URP-HighFidelity*") -Destination (Join-Path $Fixture $renderer)
Copy-Item -Path (Join-Path $UnityProject "$hunter/ministrider_shader.shadergraph*"),
    (Join-Path $UnityProject "$hunter/MinistriderRealtimeLighting.hlsl*") -Destination (Join-Path $Fixture $hunter)
foreach ($name in 'ProjectVersion.txt', 'ProjectSettings.asset', 'GraphicsSettings.asset', 'QualitySettings.asset') {
    Copy-Item -LiteralPath (Join-Path $UnityProject "ProjectSettings/$name") -Destination (Join-Path $Fixture 'ProjectSettings')
}
if ($Bundle) {
    $graphics = Join-Path $Fixture 'ProjectSettings/GraphicsSettings.asset'
    $settings = Get-Content -Raw -LiteralPath $graphics
    $settings = $settings -replace '(?m)^(  m_LightmapStripping:) \d+', '$1 1'
    $settings = $settings -replace '(?m)^(  m_LightmapKeep\w+:) \d+', '$1 1'
    Set-Content -LiteralPath $graphics -Value $settings -NoNewline
}
$managed = & dotnet msbuild (Join-Path $repo 'GPhys/GPhys.csproj') -getProperty:BepInExAssemblyPath
if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve the Harmony assembly.' }
Get-ChildItem -LiteralPath $managed -File | Where-Object Name -match '^(0Harmony|MonoMod\..*|Mono\.Cecil.*)\.dll$' |
    Copy-Item -Destination (Join-Path $assets 'Plugins')

$packages = [ordered]@{ 'com.unity.modules.xr' = '1.0.0'; 'com.unity.modules.assetbundle' = '1.0.0'; 'com.unity.modules.imageconversion' = '1.0.0' }
foreach ($name in 'burst','collections','mathematics','render-pipelines.core','render-pipelines.universal-config',
        'render-pipelines.universal','rendering.light-transport','searcher','shadergraph','test-framework.performance',
        'xr.management','xr.mock-hmd') {
    $package = Get-ChildItem -LiteralPath (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" |
        Select-Object -First 1
    if (!$package) { throw "Unity package com.unity.$name is not cached." }
    $packages["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{dependencies = $packages} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Fixture 'Packages/manifest.json')

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$log = Join-Path $Fixture "uber-$stamp.log"
$result = Join-Path $Fixture "uber-$stamp.txt"
$entry = if ($Bundle) { 'UberShaderFixture.Build' } elseif ($Runtime) { 'UberShaderFixture.BuildRuntime' } else { 'UberShaderFixture.Run' }
$editorArgs = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
    '-executeMethod', $entry, '-logFile', ('"{0}"' -f $log), '-uberResult', ('"{0}"' -f $result), '-job-worker-count', '7')
if ($Bundle) {
    $variants = Join-Path $PSScriptRoot 'MaterialKeywords.txt'
    if (!(Test-Path -LiteralPath $variants)) { throw "Missing keyword signatures at $variants." }
    $editorArgs += @('-quit', '-uberVariants', ('"{0}"' -f $variants))
}
if ($TestBundle) {
    $resolved = (Resolve-Path -LiteralPath $TestBundle).Path
    $editorArgs += @('-uberBundle', ('"{0}"' -f $resolved))
}
if ($Runtime) {
    if (!$TestBundle) { throw 'Provide the built shader bundle with -TestBundle.' }
    $editorArgs += '-quit'
}
$editor = Start-Process -FilePath $Unity -ArgumentList $editorArgs -WindowStyle Hidden -PassThru
Write-Output $log
Wait-Process -InputObject $editor -Timeout 1800
if ($editor.ExitCode -ne 0 -or !(Test-Path -LiteralPath $result) -or (Get-Content -Raw -LiteralPath $result) -cne 'PASS') {
    throw "UberShader fixture failed. See $log"
}
if ($Bundle) {
    Copy-Item -LiteralPath (Join-Path $Fixture 'UberShaderOutput/gphys-gt-uber') -Destination (Join-Path $repo 'GPhys/Shaders/gphys-gt-uber')
}
if ($Runtime) {
    $playerLog = Join-Path $Fixture "uber-player-$stamp.log"
    $playerResult = Join-Path $Fixture "uber-player-$stamp.txt"
    $player = Start-Process -FilePath (Join-Path $Fixture 'UberShaderOutput/Player/UberShaderCheck.exe') -ArgumentList @(
        '-batchmode', '-force-d3d11', '-logFile', ('"{0}"' -f $playerLog),
        '-uberRuntimeResult', ('"{0}"' -f $playerResult), '-uberBundle', ('"{0}"' -f $resolved)
    ) -WindowStyle Hidden -PassThru
    Wait-Process -InputObject $player -Timeout 60
    if ($player.ExitCode -ne 0 -or !(Test-Path -LiteralPath $playerResult) -or
        (Get-Content -Raw -LiteralPath $playerResult) -cne 'PASS') {
        throw "UberShader player regression failed. See $playerLog"
    }
    Write-Output $playerLog
}
