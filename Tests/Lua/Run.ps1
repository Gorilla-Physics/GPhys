# the real lua code, console and addon loader in an empty project. about a minute once unity has imported it.
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysLuaFixture'),
    [string]$Only = ''
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$gphys = Join-Path $repo 'GPhys'
$runtime = Join-Path $Fixture 'Assets/Runtime'
$editor = Join-Path $Fixture 'Assets/Editor'
foreach ($mine in $runtime, $editor, (Join-Path $Fixture 'LuaOutput')) { if (Test-Path -LiteralPath $mine) { Remove-Item -LiteralPath $mine -Recurse -Force } }
New-Item -ItemType Directory -Path $runtime, $editor, (Join-Path $Fixture 'Packages'), (Join-Path $Fixture 'ProjectSettings') -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $Fixture 'Packages/manifest.json'), '{"dependencies":{"com.unity.inputsystem":"1.14.2","com.unity.ugui":"2.0.0","com.unity.nuget.newtonsoft-json":"3.2.1","com.unity.modules.ai":"1.0.0","com.unity.modules.animation":"1.0.0","com.unity.modules.assetbundle":"1.0.0","com.unity.modules.audio":"1.0.0","com.unity.modules.imageconversion":"1.0.0","com.unity.modules.imgui":"1.0.0","com.unity.modules.particlesystem":"1.0.0","com.unity.modules.physics":"1.0.0","com.unity.modules.terrain":"1.0.0","com.unity.modules.unitywebrequest":"1.0.0","com.unity.modules.unitywebrequestaudio":"1.0.0","com.unity.modules.vr":"1.0.0","com.unity.modules.xr":"1.0.0"}}')
[IO.File]::WriteAllText((Join-Path $Fixture 'Assets/csc.rsp'), "-langversion:preview`n-nowarn:0108,0114,0169,0414,0436,0649,0618,1591")

Copy-Item -LiteralPath (Join-Path $gphys 'ThirdParty/MoonSharp') -Destination $runtime -Recurse
Copy-Item -LiteralPath (Join-Path $gphys 'Types/Lua') -Destination $runtime -Recurse
Copy-Item -LiteralPath (Join-Path $gphys 'Types/GPLang') -Destination $runtime -Recurse
foreach ($file in 'Types/PluginLoader.cs', 'Types/GConsole.cs', 'Types/Log.cs', 'Abstracts/Singleton.cs', 'Abstracts/IGPhysPlugin.cs', 'Plugin/Spawning/Plugin.Custom.cs', 'Types/Objects/Beam.cs',
    'Types/NpcPossession.cs', 'Types/NpcPossessionRig.cs', 'Types/NpcPossessionViews.cs', 'Types/VehicleRider.cs', 'Types/VehicleSeatPose.cs', 'Types/Objects/RetroPlayerTargets.cs') {
    Copy-Item -LiteralPath (Join-Path $gphys $file) -Destination $runtime
}
# the registering half of Plugin.cs is worth running for real, so lift it out.
$plugin = [IO.File]::ReadAllText((Join-Path $gphys 'Plugin.cs')).Replace("`r`n", "`n")
$register = [regex]::Match($plugin, '(?s)        public void RegisterCustomPlugin.*?(?=\n        public void IgnoreAllPlayerColliders)').Value
$loop = [regex]::Match($plugin, '(?s)            for \(int i = 0; i < customPlugins\.Count; i\+\+\)\n            \{.*?\n            \}').Value
if (!$register -or !$loop) { throw 'Plugin.cs moved around, the lua fixture needs its addon registering and update loop.' }
$suit = [IO.File]::ReadAllText((Join-Path $gphys 'Types/HEVSuit.cs')).Replace("`r`n", "`n")
$holdables = [regex]::Match($suit, '(?s)        public void RegisterCustomHoldable.*?(?=\n        public void SetHoldable)').Value
if (!$holdables) { throw 'HEVSuit.cs moved around, the lua fixture needs its custom holdables.' }
$booms = [IO.File]::ReadAllText((Join-Path $gphys 'Types/ExplosionLibrary.cs')).Replace("`r`n", "`n")
$explosion = [regex]::Match($booms, '(?s)        public class ExplosionData\n.*?\n        \}(?=\n)').Value
if (!$explosion) { throw 'ExplosionLibrary.cs moved around, the lua fixture needs its ExplosionData.' }
$npc = [IO.File]::ReadAllText((Join-Path $gphys 'Abstracts/GNPC.cs')).Replace("`r`n", "`n")
$possession = [regex]::Match($npc, '(?s)        public bool isBeingMindControlled =>.*?HitWithPossessedMelee.*?\n        \}\n').Value
if (!$possession) { throw 'GNPC.cs moved around, the lua fixture needs its possession hooks.' }
$guns = [IO.File]::ReadAllText((Join-Path $gphys 'Types/ShootLibrary.cs')).Replace("`r`n", "`n")
$players = [regex]::Match($guns, '(?s)        internal static bool IsRemotePlayer.*?(?=\n        private static void PlayShotBlood)').Value
if (!$players) { throw 'ShootLibrary.cs moved around, the lua fixture needs its IsLocalPlayer.' }
$stubs = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'LuaStubs.cs'))
[IO.File]::WriteAllText((Join-Path $runtime 'LuaStubs.cs'), $stubs.Replace('//REGISTER//', $register).Replace('//HOLDABLES//', $holdables).Replace('//EXPLOSION//', $explosion).Replace('//POSSESSION//', $possession).Replace('//PLAYERS//', $players).Replace('//UPDATE//', "void Update()`n{`n$loop`n}"))
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LuaFixture.cs') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $gphys 'DevInfo/Templates/follower_cube.lua') -Destination (Join-Path $Fixture 'Assets/follower_cube.lua.txt')
Copy-Item -LiteralPath (Join-Path $gphys 'DevInfo/Templates/possessed_cube.lua') -Destination (Join-Path $Fixture 'Assets/possessed_cube.lua.txt')
New-Item -ItemType Directory -Path (Join-Path $Fixture 'LuaOutput') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $gphys 'DevInfo/Templates/cube_trouble') -Destination (Join-Path $Fixture 'LuaOutput') -Recurse
Copy-Item -LiteralPath (Join-Path $gphys 'DevInfo/Templates/fake_virus.lua') -Destination (Join-Path $Fixture 'LuaOutput')

# one of each thing thats a pain to make in a test.
$extras = Join-Path $Fixture 'LuaOutput/extras'
New-Item -ItemType Directory -Path $extras -Force | Out-Null
foreach ($kind in 'ogg', 'mp3') {
    $found = Get-ChildItem -LiteralPath "$UnityProject/Assets" -Filter "*.$kind" -Recurse -File | Where-Object Length -lt 300KB | Select-Object -First 1
    if ($found) { Copy-Item -LiteralPath $found.FullName -Destination (Join-Path $extras "noise.$kind") }
}
$found = Get-ChildItem -LiteralPath "$UnityProject/Assets/StreamingAssets" -File | Where-Object { !$_.Extension -and $_.Length -lt 2MB -and $_.Length -gt 5KB } | Sort-Object Length | Select-Object -First 1
if ($found) { Copy-Item -LiteralPath $found.FullName -Destination (Join-Path $extras 'stuff.bundle') }

# the real spawn menu, for a photo of the question on it.
$bundled = 'Assets/BundledAssets/GPhys'
foreach ($asset in "$bundled/Prefabs/SpawnMenu_P.prefab") {
    New-Item -ItemType Directory -Path (Split-Path -Parent (Join-Path $Fixture $asset)) -Force | Out-Null
    Copy-Item -LiteralPath "$UnityProject/$asset", "$UnityProject/$asset.meta" -Destination (Split-Path -Parent (Join-Path $Fixture $asset))
}
New-Item -ItemType Directory -Path (Join-Path $Fixture "$bundled/Fonts") -Force | Out-Null
Get-ChildItem -LiteralPath "$UnityProject/$bundled/Fonts" -File | Copy-Item -Destination (Join-Path $Fixture "$bundled/Fonts")
if (-not (Test-Path -LiteralPath (Join-Path $Fixture 'Assets/TextMesh Pro'))) { Copy-Item -LiteralPath "$UnityProject/Assets/TextMesh Pro" -Destination (Join-Path $Fixture 'Assets') -Recurse }

# the real bundle, opened where it is. without one built, the asset half of the test says it was skipped.
$env:GPHYS_LUA_ONLY = $Only
$env:GPHYS_BUNDLE = "$UnityProject/Assets/StreamingAssets/gphys"
$log = Join-Path $Fixture 'lua.log'
$process = Start-Process -FilePath $Unity -ArgumentList '-batchmode', '-force-d3d11', '-job-worker-count', '2', '-projectPath', "`"$Fixture`"", '-executeMethod', 'LuaFixture.Begin', '-logFile', "`"$log`"" -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(540000)) { $process.Kill(); throw "The lua fixture hung. See $log." }
$result = Join-Path $Fixture 'LuaOutput/result.txt'
if (-not (Test-Path -LiteralPath $result)) {
    Select-String -LiteralPath $log -Pattern 'error CS|executeMethod' | ForEach-Object { $_.Line } | Sort-Object -Unique | Select-Object -First 25
    throw "The lua fixture never finished. See $log."
}
$verdict = [IO.File]::ReadAllText($result).Trim()
Write-Output $verdict
if ($verdict -notmatch '^PASS') { throw "The lua check failed. See $log." }
