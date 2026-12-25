# Bakes the Be The Monster maps inside GPhysUnity and builds the bethemonster and bethemonsterscenes
# bundles into GPhysUnity's StreamingAssets. GPhysUnity must not be open in the Unity editor.
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [switch]$SkipMaps
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$target = Join-Path $UnityProject 'Assets/BundledAssets/BeTheMonster'
$models = Join-Path $target 'Models'
$audio = Join-Path $target 'Audio'
foreach ($name in @('chainsaw_monster.gpmm', 'chainsaw_monster_parts.png', 'chainsaw_monster_chain.png', 'chainsaw_monster_rig.txt')) {
    if (-not (Test-Path -LiteralPath (Join-Path $models $name) -PathType Leaf)) { throw "Missing monster model input $name in $models." }
}
$gpmm = Get-Item -LiteralPath (Join-Path $models 'chainsaw_monster.gpmm')
foreach ($name in @('chainsaw_monster_parts.png', 'chainsaw_monster_chain.png', 'chainsaw_monster_rig.txt')) {
    $beside = Get-Item -LiteralPath (Join-Path $models $name)
    if ($beside.LastWriteTime -gt $gpmm.LastWriteTime.AddMinutes(2)) {
        Write-Warning ("chainsaw_monster.gpmm ({0:yyyy-MM-dd HH:mm}) is older than $name ({1:yyyy-MM-dd HH:mm}). " -f $gpmm.LastWriteTime, $beside.LastWriteTime +
            'Re-export the monster model first, or this bundle keeps the previous mesh.')
    }
}
foreach ($kind in @('monster', 'gore')) {
    if (-not (Get-ChildItem -LiteralPath $audio -File -Filter "$($kind)_*.wav" | Select-Object -First 1)) {
        throw "No $kind sounds in $audio."
    }
}
$source = Join-Path $target 'Source'
New-Item -ItemType Directory -Force $source, (Join-Path $target 'Shaders') | Out-Null
Remove-Item (Join-Path $target 'Editor') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $target 'Editor.meta') -Force -ErrorAction SilentlyContinue
Get-ChildItem $source -Filter '*.cs' | Remove-Item
foreach ($file in Get-ChildItem (Join-Path $root 'GPhys/Types/GameModes') -Filter 'MonsterMap*.cs' | Where-Object Name -ne 'MonsterMapPropSync.cs') {
    $text = [IO.File]::ReadAllText($file.FullName)
    [IO.File]::WriteAllText((Join-Path $source $file.Name), "#if UNITY_EDITOR`n$text`n#endif`n")
}
$bundleBuilder = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'BeTheMonsterBundles.cs'))
$oldSounds = 'Sounds = Root + "/Sounds"'
if (-not $bundleBuilder.Contains($oldSounds)) { throw 'Update the sound folder in the staged bundle builder.' }
$bundleBuilder = $bundleBuilder.Replace($oldSounds, 'Sounds = Root + "/Audio"')
[IO.File]::WriteAllText((Join-Path $source 'BeTheMonsterBundles.cs'), $bundleBuilder)
foreach ($name in @('MonsterAssets.cs', 'MonsterModel.cs')) {
    $text = [IO.File]::ReadAllText((Join-Path $root "GPhys/Types/Monster/$name"))
    [IO.File]::WriteAllText((Join-Path $source $name), "#if UNITY_EDITOR`n$text`n#endif`n")
}
Copy-Item (Join-Path $root 'Tests/Monster/ChainsawMonsterBundle.cs') -Destination $source
Copy-Item (Join-Path $root 'GPhys/Shaders/SourceSurface.shader') -Destination (Join-Path $target 'Shaders')
Copy-Item (Join-Path $root 'GPhys/Shaders/SecurityMonitor.shader') -Destination (Join-Path $target 'Shaders')
$output = Join-Path $PSScriptRoot 'Review/bundles'
New-Item -ItemType Directory -Force $output | Out-Null
$log = Join-Path $output 'unity.log'
$report = Join-Path $output 'report.txt'
Remove-Item $report -ErrorAction SilentlyContinue
$editor = Start-Process -FilePath $Unity -ArgumentList (@('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
    '-executeMethod', 'BeTheMonsterBundles.BuildFromCommandLine', '-beTheMonsterReport', ('"{0}"' -f $report),
    '-logFile', ('"{0}"' -f $log)) + $(if ($SkipMaps) { @('-beTheMonsterSkipMaps') } else { @() })) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 3600
if (Test-Path $report) { Get-Content $report }
if ($editor.ExitCode -ne 0) { throw "Be The Monster bundle build failed. See $log." }
