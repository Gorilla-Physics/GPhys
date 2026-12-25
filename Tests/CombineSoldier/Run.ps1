<#
.SYNOPSIS
    Checks and films the ported npc_combine_s in an isolated Unity project.

.DESCRIPTION
    Bakes the Combine Soldier animation library, five face variants, shotgun and grenade props and audio clips
    from the Half-Life 2 VPKs into GPhysUnity/Assets/BundledAssets/GPhys/NPCs/CombineSoldier if missing,
    then runs Tests/GoldSrcMaps/Run.ps1 -CombineSoldier. That builds an isolated project, packs a
    gphys bundle, asserts models, weapons, squad movement, cover and flank schedules, radio hooks,
    SMG/AR2/shotgun combat, HL2 frag grenades, Elite AR2 alt-fire, rappelling, melee bashing and death,
    and films the clips. Videos go to Tests/CombineSoldier/Videos/*.mp4 and stills to
    Tests/CombineSoldier/Screenshots/*.png.
#>
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$assets = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/NPCs/CombineSoldier'
$shotgun = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/NPCs/Citizen/Props/cit_prop_w_shotgun.bytes'
$grenade = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/NPCs/Citizen/Props/cit_prop_w_grenade.bytes'
$grenadeTexture = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/NPCs/Citizen/Props/cit_prop_w_grenade_w_grenadesheet.png'
if (!(Test-Path -LiteralPath (Join-Path $assets 'Faces/CombineSoldierFace.bytes')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'Faces/CombineEliteFace.bytes')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'Textures/combine_combine_soldier_combine_elite.png')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'CombineSoldierAnims.bytes')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'Audio/combine_chirp_alert.wav')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'Audio/hl2_grenade_explode1.wav')) -or
    !(Test-Path -LiteralPath (Join-Path $assets 'Audio/hl2_grenade_tick.wav'))) {
    & python (Join-Path $PSScriptRoot 'bake_combine.py') anims face audio
    if ($LASTEXITCODE -ne 0) { throw 'Could not bake the Combine Soldier faces, animations and audio.' }
}
if (!(Test-Path -LiteralPath $shotgun) -or !(Test-Path -LiteralPath $grenade) -or
    !(Test-Path -LiteralPath $grenadeTexture)) {
    & python (Join-Path $PSScriptRoot 'bake_shotgun.py')
    if ($LASTEXITCODE -ne 0) { throw 'Could not bake the weapon props.' }
}
$options = @{}
if ($Fixture) { $options.Fixture = $Fixture }
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -CombineSoldier -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Combine Soldier check failed. See its log.' }
