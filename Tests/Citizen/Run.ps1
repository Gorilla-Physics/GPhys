<#
.SYNOPSIS
    Authors the Citizen's assets in the real project, then films and asserts the ported npc_citizen.

.DESCRIPTION
    Two phases:

      1. -Apply (on by default) copies CitizenAssets.cs into the real Unity project and runs
         CitizenAssets.Apply in batch mode. That verifies the 75 baked faces, the two animation
         libraries, the textures, the baked response rules and the four spawn icons, and tags the
         Citizen files, the eye shader, SourceScenes.bytes and the citizen voice lines with the
         gphys bundle name. These are committed assets, so this phase touches the real project.

      2. The film, which runs through Tests/GoldSrcMaps/Run.ps1 -Citizen. That builds an isolated
         project, packs a gphys bundle from the citizen assets, runs all ten clips, writes
         Tests/Citizen/Videos/*.mp4 and flex_report.txt, and fails loudly on any assertion.

    Pass -SkipApply when the assets are already authored and you only want the film again.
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
    $staged = Join-Path $editor 'CitizenAssets.cs'
    $written = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CitizenAssets.cs') -Destination $staged -Force
        $written = $true
        $log = Join-Path $env:TEMP ('GPhysCitizenApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Citizen assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'CitizenAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 1200
        if (-not $process.HasExited) { throw "Authoring the Citizen assets timed out. See $log." }
        if ($process.ExitCode -ne 0) { throw "Authoring the Citizen assets failed. See $log." }
        Write-Output 'Citizen assets authored.'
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
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Citizen -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Citizen film run failed. See its log.' }
