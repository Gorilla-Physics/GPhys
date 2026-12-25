# the Gonarch fixture already runs the real particle player, so this stages that one and puts the Advisor in it.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysAdvisorFixture'),
    [string]$Clips = '',
    [switch]$SkipStage, # the fixture is staged already, only refresh the Advisor and the takes.
    [switch]$NoVideo
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$runtime = Join-Path $Fixture 'Assets/FixtureRuntime'
$editor = Join-Path $Fixture 'Assets/Editor'
$objects = Join-Path $repo 'GPhys/Types/Objects'
if (-not $SkipStage) {
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Gonarch -CompileOnly -UnityProject $UnityProject -Unity $Unity -Fixture $Fixture

Remove-Item -LiteralPath (Join-Path $editor 'GonarchFixture.cs') -Force
$text = [IO.File]::ReadAllText("$objects/CombineTurrets.cs").Replace("`r`n", "`n")
$a = $text.IndexOf('        public static bool IsAlive(Transform t)')
$b = $text.IndexOf('        public static Vector3 ApplySpread')
if ($a -lt 0 -or $b -lt $a) { throw 'CombineTurrets.cs moved around, the fixture needs its targeting code.' }
$turrets = "using GPhys.Abstracts;`nusing System.Collections.Generic;`nusing UnityEngine;`nusing static GPhys.Abstracts.GNPC;`n" +
    "namespace GPhys.Types.Objects`n{`n    internal static class CombineTurrets`n    {`n        public static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f);`n" + $text.Substring($a, $b - $a) + "    }`n}`n"
[IO.File]::WriteAllText("$runtime/AdvisorTurrets.cs", $turrets)
$game = Join-Path $runtime 'FixtureGame.cs'
$text = [IO.File]::ReadAllText($game)
foreach ($name in 'HL2FXLibrary', 'ExplosionLibrary', 'NpcPossession', 'Driver') { $text = $text -creplace "\bclass $name\b", "partial class $name" }
[IO.File]::WriteAllText($game, $text)
& python -I (Join-Path $PSScriptRoot 'collect_assets.py') $UnityProject $Fixture
if ($LASTEXITCODE -ne 0) { throw 'Could not collect the Advisor assets.' }
foreach ($relative in & python -I (Join-Path $repo 'Tests/Walkers/collect_deps.py') $UnityProject 'BundledAssets/GPhys/Prefabs/AcidSpit_P.prefab') {
    $source = Join-Path $UnityProject $relative
    if ($relative -match '\.(cs|dll)$' -or !(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
    New-Item -ItemType Directory -Path (Split-Path (Join-Path $Fixture $relative)) -Force | Out-Null
    foreach ($end in '', '.meta') { if (Test-Path -LiteralPath "$source$end") { Copy-Item -LiteralPath "$source$end" -Destination (Join-Path $Fixture "$relative$end") -Force } }
}
Copy-Item -LiteralPath (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/HL2FX/SourceParticles.bytes') -Destination $Fixture
}
[IO.File]::WriteAllText("$runtime/Advisor.cs", [IO.File]::ReadAllText("$objects/Advisor.cs").Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType'))
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/AirPatrol.cs'), (Join-Path $PSScriptRoot 'AdvisorStubs.cs') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AdvisorFixture.cs') -Destination $editor

$output = Join-Path $Fixture 'AdvisorOutput'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$result = Join-Path $output 'result.txt'
if (Test-Path -LiteralPath $result) { Remove-Item -LiteralPath $result }
$env:ADVISOR_CLIPS = $Clips
$log = Join-Path $Fixture 'advisor.log'
$process = Start-Process -FilePath $Unity -ArgumentList '-batchmode', '-force-d3d11', '-projectPath', "`"$Fixture`"", '-executeMethod', 'AdvisorFixture.Begin', '-logFile', "`"$log`"" -WindowStyle Hidden -PassThru
Wait-Process -InputObject $process -Timeout 1500
if (-not (Test-Path -LiteralPath $result)) {
    Select-String -LiteralPath $log -Pattern 'error CS' | Select-Object -First 25 | ForEach-Object { $_.Line } | Sort-Object -Unique
    throw "The Advisor fixture never finished. See $log."
}
$verdict = [IO.File]::ReadAllText($result).Trim()
Write-Output $verdict
if (-not $NoVideo) {
    $videos = Join-Path $PSScriptRoot 'Videos'; $shots = Join-Path $PSScriptRoot 'Screenshots'
    New-Item -ItemType Directory -Path $videos, $shots -Force | Out-Null
    foreach ($take in Get-ChildItem -LiteralPath $output -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'frames/0000.jpg') }) {
        & ffmpeg -y -hide_banner -loglevel error -framerate 20 -i (Join-Path $take.FullName 'frames/%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart (Join-Path $videos "$($take.Name).mp4")
    }
    Copy-Item -Path (Join-Path $output 'Screenshots/*.png') -Destination $shots -Force
}
if ($verdict -notmatch '^PASS') { throw "The Advisor check failed. See $log." }
