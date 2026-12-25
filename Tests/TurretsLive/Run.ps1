param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysTurretFixture'),
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe'
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath "$Fixture/Assets/BundledAssets/GPhys/Prefabs/CombineCamera_P.prefab")) {
    & (Join-Path $PSScriptRoot '../Turrets/Run.ps1') -Fixture $Fixture
}
$src = Join-Path $PSScriptRoot '../../GPhys/Types/Objects'
$live = Join-Path $Fixture 'Assets/LiveScripts'
New-Item -ItemType Directory -Force -Path $live | Out-Null
Copy-Item "$src/CombineTurrets.cs", "$src/FloorTurret.cs", "$src/CeilingTurret.cs", "$src/GroundTurret.cs", "$src/CombineCamera.cs", "$src/Beam.cs",
    "$PSScriptRoot/TurretLiveStubs.cs" -Destination $live -Force
Copy-Item "$PSScriptRoot/TurretLiveFixture.cs" -Destination "$Fixture/Assets/Editor" -Force
$log = Join-Path $Fixture 'turrets-live.log'
foreach ($f in 'live-report.txt', 'live-frames.txt') { Remove-Item -LiteralPath (Join-Path $Fixture $f) -ErrorAction SilentlyContinue }
try {
    $process = Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList @(
        '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Fixture),
        '-executeMethod', 'TurretLiveFixture.Run', '-logFile', ('"{0}"' -f $log))
    Wait-Process -InputObject $process -Timeout 1800
} finally {
    Remove-Item -LiteralPath $live -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "$live.meta", "$Fixture/Assets/Editor/TurretLiveFixture.cs", "$Fixture/Assets/Editor/TurretLiveFixture.cs.meta" -Force -ErrorAction SilentlyContinue
}
$compile = Select-String -LiteralPath $log -Pattern 'error CS\d+' | Select-Object -First 10
if ($compile) { $compile | ForEach-Object { $_.Line }; throw "Live fixture didn't compile. See $log" }
if (Test-Path -LiteralPath "$Fixture/live-report.txt") { Get-Content "$Fixture/live-report.txt" }
$count = if (Test-Path -LiteralPath "$Fixture/live-frames.txt") { [int](Get-Content "$Fixture/live-frames.txt") } else { 0 }
if ($count -gt 0) {
    $videos = Join-Path $PSScriptRoot 'Videos'
    New-Item -ItemType Directory -Force -Path $videos | Out-Null
    & $Ffmpeg -y -loglevel error -framerate 30 -i "$Fixture/LiveFrames/f%05d.png" -frames:v $count -c:v libx264 -pix_fmt yuv420p -crf 20 "$videos/TurretsLive.mp4"
}
if (!(Select-String -LiteralPath $log -SimpleMatch 'Turret live fixture passed' -Quiet)) { throw "Turret live fixture failed. See $log" }
Write-Output 'PASS'
