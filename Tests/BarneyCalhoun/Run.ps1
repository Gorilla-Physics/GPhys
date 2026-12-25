<#
.SYNOPSIS
    Checks the ported npc_barney in an isolated Unity project.

.DESCRIPTION
    Two phases:

      1. -Apply (on by default) copies BarneyCalhounAssets.cs into the real Unity project and runs
         BarneyCalhounAssets.Apply in batch mode. That verifies the baked face, animation library,
         textures and audio, and tags the Barney files, the shared scene bank, the response rules
         and the HL2 and Episode One Barney voice lines with the gphys bundle name. These are committed assets, so
         this phase touches the real project and needs the Unity editor closed.

      2. The check, which runs through Tests/GoldSrcMaps/Run.ps1 -BarneyCalhoun. That builds an
         isolated project, packs a gphys bundle from the barney assets, asserts the face data,
         phoneme controllers, animation library, audio clips, expression scenes, lip sync, AR2
         and use-key squad toggle, and films him idling, talking, following, shooting and dying.
         The clips go to Tests/BarneyCalhoun/Videos/*.mp4 and the stills to Screenshots/*.png.
         It fails loudly on any assertion.

    Pass -SkipApply when the assets are already authored and you only want the check again.
#>
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [switch]$SkipApply,
    [switch]$ApplyOnly,
    [string]$Fixture
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }

if (-not $SkipApply) {
    $editor = Join-Path $UnityProject 'Assets/Editor'
    if (-not (Test-Path -LiteralPath $editor -PathType Container)) { throw "No Assets/Editor in $UnityProject." }
    $staged = Join-Path $editor 'BarneyCalhounAssets.cs'
    $written = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BarneyCalhounAssets.cs') -Destination $staged -Force
        $written = $true
        $log = Join-Path $env:TEMP ('GPhysBarneyApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Barney Calhoun assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'BarneyCalhounAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 1200
        if (-not $process.HasExited) { throw "Authoring the Barney Calhoun assets timed out. See $log." }
        if ($process.ExitCode -ne 0) { throw "Authoring the Barney Calhoun assets failed. See $log." }
        Write-Output 'Barney Calhoun assets authored.'
    }
    finally {
        if ($written) {
            Remove-Item -LiteralPath $staged -Force -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath "$staged.meta" -Force -ErrorAction SilentlyContinue
        }
    }
}

if ($ApplyOnly) { return }

$options = @{}
if ($Fixture) { $options.Fixture = $Fixture }
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -BarneyCalhoun -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Barney Calhoun check failed. See its log.' }
