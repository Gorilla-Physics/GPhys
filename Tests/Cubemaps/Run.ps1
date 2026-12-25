param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.1.9f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP ('GPhysCubemaps-' + [guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
New-Item -ItemType Directory -Path "$Fixture/Assets", "$Fixture/Packages", "$Fixture/ProjectSettings" | Out-Null
Copy-Item -Path "$repo/GPhys/Types/Maps/Reflections/*.cs" -Destination "$Fixture/Assets"
Copy-Item -LiteralPath "$PSScriptRoot/CubemapRegression.cs" -Destination "$Fixture/Assets"
Set-Content "$Fixture/Packages/manifest.json" '{"dependencies":{"com.unity.modules.physics":"1.0.0","com.unity.modules.terrain":"1.0.0","com.unity.modules.terrainphysics":"1.0.0"}}'
$version = Split-Path (Split-Path (Split-Path $Unity -Parent) -Parent) -Leaf
Set-Content "$Fixture/ProjectSettings/ProjectVersion.txt" "m_EditorVersion: $version"
$log = Join-Path $Fixture 'unity.log'
$process = Start-Process -FilePath $Unity -ArgumentList "-batchmode -projectPath `"$Fixture`" -executeMethod CubemapRegression.Run -logFile `"$log`" -force-d3d11" -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(300000)) {
    Stop-Process -Id $process.Id
    throw "Cubemap regression timed out. See $log"
}
if ($process.ExitCode -ne 0) { throw "Cubemap regression failed. See $log" }
Select-String -Path $log -SimpleMatch '[Cubemaps]', 'Cubemap regression passed.'
if (!(Select-String -Path $log -SimpleMatch 'Cubemap regression passed.' -Quiet)) {
    throw "Cubemap regression did not run. See $log"
}
