# clicks through the real context menu in a throwaway unity project, and leaves pictures in its Sheets folder.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysContextMenu')
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$scripts = Join-Path $Fixture 'Assets/Scripts'
foreach ($folder in $scripts, (Join-Path $Fixture 'Packages'), (Join-Path $Fixture 'ProjectSettings')) { New-Item -ItemType Directory -Path $folder -Force | Out-Null }
Copy-Item "$PSScriptRoot/*.cs", "$repo/GPhys/Types/ContextMenu/*.cs", "$repo/GPhys/Types/WeaponSelection.cs", "$repo/GPhys/Types/WeaponSelectPack.cs" $scripts -Force
Copy-Item "$repo/GPhys/Hud/context_menu.bin" $Fixture -Force
foreach ($name in 'ProjectVersion.txt', 'ProjectSettings.asset') { Copy-Item "$UnityProject/ProjectSettings/$name" "$Fixture/ProjectSettings" -Force }
$dependencies = [ordered]@{}
foreach ($name in 'ai', 'animation', 'audio', 'imageconversion', 'imgui', 'physics', 'uielements') { $dependencies["com.unity.modules.$name"] = '1.0.0' }
$package = Get-ChildItem (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter 'com.unity.inputsystem@*' | Select-Object -First 1
if (!$package) { throw 'the input system package is not cached' }
$dependencies['com.unity.inputsystem'] = 'file:' + $package.FullName.Replace('\', '/')
@{dependencies = $dependencies } | ConvertTo-Json | Set-Content (Join-Path $Fixture 'Packages/manifest.json')

$log = Join-Path $Fixture 'run.log'
$result = Join-Path $Fixture 'result.txt'
Remove-Item $result -ErrorAction SilentlyContinue
$editor = Start-Process $Unity -WindowStyle Hidden -PassThru -ArgumentList '-batchmode', '-force-d3d11', '-projectPath', "`"$Fixture`"", '-executeMethod', 'ContextMenuFixture.Begin', '-logFile', "`"$log`""
Wait-Process -InputObject $editor -Timeout 280 -ErrorAction SilentlyContinue
if (!$editor.HasExited) { Stop-Process -Id $editor.Id -Force; throw "timed out, see $log" }
Select-String $log -Pattern '^Assets.*error CS\d+' | Select-Object -First 25 -Unique | ForEach-Object Line
Select-String $log -Pattern '^(PASS|EXCEPTION) ' | ForEach-Object Line
if (!(Test-Path $result) -or (Get-Content $result -Raw) -ne 'PASS') { if (Test-Path $result) { Get-Content $result -TotalCount 6 }; throw "failed, see $log" }
"pictures in $Fixture\Sheets"
