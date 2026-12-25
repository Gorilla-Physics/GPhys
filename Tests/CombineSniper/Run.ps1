# Checks and films the sandbox Combine Sniper on his own, in the Combine Soldier's isolated project.
# The full Tests/CombineSoldier/Run.ps1 runs these too.
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Fixture = (Join-Path $env:TEMP 'GPhysCombineSniper')
)
$ErrorActionPreference = 'Stop'
$env:GPHYS_SNIPER = '1'
try { & (Join-Path $PSScriptRoot '../GoldSrcMaps/Run.ps1') -CombineSoldier -UnityProject $UnityProject -Unity $Unity -Fixture $Fixture }
finally { $env:GPHYS_SNIPER = $null }
