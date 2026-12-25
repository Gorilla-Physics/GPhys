<#
.SYNOPSIS
    Ragdolls the starved houndeye in a throwaway project and writes screenshots to Tests/StarvedHoundeye/out.

.DESCRIPTION
    Copies HD Houndeye.fbx (and its run clip, for a live pose) out of the real project, stages the shipped
    GPhys/Types/Objects/StarvedHoundeyeRagdoll.cs next to the fixture, and runs StarvedHoundeyeFixture.Run.
    The real project is only read, so this works with the editor open on it.
#>
param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Work = (Join-Path $env:TEMP 'GPhysStarvedHoundeyeFixture')
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$rig = Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Models/hl2-beta-houndeye-rig/source'
$out = Join-Path $PSScriptRoot 'out'

New-Item -ItemType Directory -Force (Join-Path $Work 'Assets/M'), (Join-Path $Work 'Assets/Editor') | Out-Null
foreach ($f in 'HD Houndeye.fbx', 'HD Houndeye.fbx.meta', 'houndeye_skeleton_run.anim', 'houndeye_skeleton_run.anim.meta') {
    Copy-Item -LiteralPath (Join-Path $rig $f) -Destination (Join-Path $Work 'Assets/M') -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StarvedHoundeyeFixture.cs') -Destination (Join-Path $Work 'Assets/Editor') -Force
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/Objects/StarvedHoundeyeRagdoll.cs') -Destination (Join-Path $Work 'Assets/Editor') -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out }

$log = Join-Path $Work 'fixture.log'
$env:FIXTURE_OUT = $out
$args = @('-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $Work), '-executeMethod', 'StarvedHoundeyeFixture.Run', '-logFile', ('"{0}"' -f $log))
if (-not (Test-Path (Join-Path $Work 'ProjectSettings'))) { $args = @('-createProject', ('"{0}"' -f $Work)) + $args }
$p = Start-Process -FilePath $Unity -ArgumentList $args -WindowStyle Hidden -PassThru
Wait-Process -InputObject $p -Timeout 900
Get-Content (Join-Path $out 'result.txt') -ErrorAction SilentlyContinue
if ($p.ExitCode -ne 0) { Select-String -Path $log -Pattern 'error CS|\[fixture\]|Exception' | Select-Object -First 20; throw "fixture failed (exit $($p.ExitCode)), log $log" }
