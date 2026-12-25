<#
.SYNOPSIS
    Checks and films the ported npc_metropolice in an isolated Unity project.

.DESCRIPTION
    Bakes the Metropolice face, animations and stunstick prop from the Half-Life 2 VPKs into
    GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Metropolice if they are missing, then runs
    Tests/GoldSrcMaps/Run.ps1 -Metropolice. That builds an isolated project, packs a gphys bundle
    from the compiled assets, asserts the face, animation library, stunstick, warning/shove
    policing, Manhack deployment, rappelling and death, and films the clips. The clips go to
    Tests/Metropolice/Videos/*.mp4 and the stills to Tests/Metropolice/Screenshots/*.png.
#>
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$assets = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/NPCs/Metropolice'
if (!(Test-Path -LiteralPath (Join-Path $assets 'Faces/MetropoliceFace.bytes')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'MetropoliceAnims.bytes'))) {
    & python (Join-Path $PSScriptRoot 'bake_police.py')
    if ($LASTEXITCODE -ne 0) { throw 'Could not bake the Metropolice face and animations.' }
}
if (!(Test-Path -LiteralPath (Join-Path $assets 'Props/cit_prop_w_stunstick.bytes'))) {
    & python (Join-Path $PSScriptRoot 'bake_stunstick.py') $UnityProject
    if ($LASTEXITCODE -ne 0) { throw 'Could not bake the stunstick prop.' }
}
$options = @{}
if ($Fixture) { $options.Fixture = $Fixture }
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Metropolice -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Metropolice check failed. See its log.' }
