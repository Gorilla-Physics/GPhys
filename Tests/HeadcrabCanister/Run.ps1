# the headcrab fixture's stage with a canister dropped on it.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysCanisterFixture'),
    [string]$Takes = 'rules,classic,fast,poison',
    [switch]$SkipStage,
    [switch]$NoVideo
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$runtime = Join-Path $Fixture 'Assets/FixtureRuntime'
$editor = Join-Path $Fixture 'Assets/Editor'
if (-not $SkipStage) {
    foreach ($mine in (Join-Path $runtime 'CanisterStubs.cs'), (Join-Path $runtime 'HeadcrabCanister.cs'), (Join-Path $editor 'CanisterFixture.cs')) {
        if (Test-Path -LiteralPath $mine) { Remove-Item -LiteralPath $mine }
    }
    & (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Headcrab -CompileOnly -UnityProject $UnityProject -Unity $Unity -Fixture $Fixture
    foreach ($relative in & python -I (Join-Path $repo 'Tests/Walkers/collect_deps.py') $UnityProject 'BundledAssets/GPhys/Prefabs/HeadcrabCanOfBeans_P.prefab' 'BundledAssets/GPhys/Icons/sprites/smoke_trail.png' 'BundledAssets/GPhys/Models/gunship/Effects/Materials/particle_smokegrenade.mat') {
        $source = Join-Path $UnityProject $relative
        if ($relative -match '\.(cs|dll)$' -or !(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
        New-Item -ItemType Directory -Path (Split-Path (Join-Path $Fixture $relative)) -Force | Out-Null
        foreach ($end in '', '.meta') { if (Test-Path -LiteralPath "$source$end") { Copy-Item -LiteralPath "$source$end" -Destination (Join-Path $Fixture "$relative$end") -Force } }
    }
    $live = Join-Path $editor 'HeadcrabLiveFixture.cs'
    [IO.File]::WriteAllText($live, [IO.File]::ReadAllText($live).Replace('public static class HeadcrabLiveFixture', 'public static partial class HeadcrabLiveFixture'))
    $game = Join-Path $runtime 'FixtureGame.cs'
    $text = [IO.File]::ReadAllText($game)
    $maker = 'public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType _) => Spawn(p, q);'
    $launch = 'public void DoLaunch(Vector3 direction) { }'
    if (!$text.Contains($maker) -or !$text.Contains($launch)) { throw 'FixtureGame.cs moved around, the canister needs its SpawnHeadcrab and DoLaunch.' }
    $text = $text.Replace($maker, 'public Func<Vector3, Quaternion, HeadcrabType, bool, GNPC> MakeHeadcrab; public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType type, bool crawl = false) => MakeHeadcrab != null ? MakeHeadcrab(p, q, type, crawl) : Spawn(p, q);')
    $text = $text.Replace($launch, 'public static Vector3 LastLaunch; public void DoLaunch(Vector3 direction) => LastLaunch = direction;')
    [IO.File]::WriteAllText($game, ($text -creplace '\bclass HL2FXLibrary\b', 'partial class HL2FXLibrary'))
}
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/HeadcrabCanister.cs'), (Join-Path $PSScriptRoot 'CanisterStubs.cs') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CanisterFixture.cs') -Destination $editor

$output = Join-Path $Fixture 'CanisterOutput'
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }
$log = Join-Path $Fixture 'canister.log'
$process = Start-Process -FilePath $Unity -ArgumentList '-batchmode', '-force-d3d11', '-projectPath', "`"$Fixture`"", '-executeMethod', 'HeadcrabLiveFixture.BeginCanister', '-takes', $Takes, '-logFile', "`"$log`"" -WindowStyle Hidden -PassThru
Wait-Process -InputObject $process -Timeout 900
$result = Join-Path $output 'result.txt'
if (-not (Test-Path -LiteralPath $result)) {
    Select-String -LiteralPath $log -Pattern 'error CS' | ForEach-Object { $_.Line } | Sort-Object -Unique | Select-Object -First 25
    throw "The canister fixture never finished. See $log."
}
$verdict = [IO.File]::ReadAllText($result).Trim()
Write-Output $verdict
if (-not $NoVideo) {
    $videos = Join-Path $PSScriptRoot 'Videos'
    New-Item -ItemType Directory -Path $videos -Force | Out-Null
    foreach ($take in Get-ChildItem -LiteralPath $output -Directory) {
        & ffmpeg -y -hide_banner -loglevel error -framerate 30 -i (Join-Path $take.FullName 'frames/%04d.jpg') -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart (Join-Path $videos "$($take.Name).mp4")
    }
}
if ($verdict -notmatch '^PASS') { throw "The canister check failed. See $log." }
