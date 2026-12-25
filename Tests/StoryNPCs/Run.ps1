<#
.SYNOPSIS
    Checks the passive HL2 story NPCs in an isolated Unity project.

.DESCRIPTION
    Two phases:

      1. -Apply (on by default) copies StoryNpcAssets.cs into the real Unity project and runs
         StoryNpcAssets.Apply in batch mode. That verifies the baked faces, animation libraries,
         textures and audio, and tags the story files, the shared scene bank, response rules and
         the story voice lines with the gphys bundle name.

      2. The check runs through Tests/GoldSrcMaps/Run.ps1 -StoryNpc. That builds an isolated
         project, packs a gphys bundle from the story assets, checks the faces, phoneme
         controllers, animation libraries, body shaders, actor aliases, choreography scenes, eye
         tracking, invulnerability, G-Man's briefcase and vanish hook, and films the clips.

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
    $staged = Join-Path $editor 'StoryNpcAssets.cs'
    $written = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StoryNpcAssets.cs') -Destination $staged -Force
        $written = $true
        $log = Join-Path $env:TEMP ('GPhysStoryApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Story NPC assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'StoryNpcAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 1200
        if (-not $process.HasExited) { throw "Authoring the Story NPC assets timed out. See $log." }
        if ($process.ExitCode -ne 0) { throw "Authoring the Story NPC assets failed. See $log." }
        Write-Output 'Story NPC assets authored.'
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
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -StoryNpc -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Story NPC check failed. See its log.' }
