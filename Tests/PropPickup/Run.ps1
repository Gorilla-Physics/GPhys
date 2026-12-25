param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Harmony,
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysPropPickupTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $Harmony) {
    $core = & dotnet msbuild (Join-Path $repo 'GPhys/GPhys.csproj') -getProperty:BepInExAssemblyPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the GPhys Harmony assembly.' }
    $Harmony = Join-Path $core '0Harmony.dll'
}
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (-not (Test-Path -LiteralPath $Harmony -PathType Leaf)) { throw "Harmony not found at $Harmony." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Plugins', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/Types/PlayerPropCarry.cs'),
    (Join-Path $repo 'GPhys/Types/PlayerPhysicsHand.cs'),
    (Join-Path $repo 'GPhys/Types/HandPhysicsInteractor.cs'),
    (Join-Path $repo 'GPhys/Abstracts/Singleton.cs'),
    (Join-Path $repo 'GPhys/Types/VehicleHandCollisions.cs'),
    (Join-Path $repo 'GPhys/Types/VehicleRider.cs'),
    (Join-Path $repo 'GPhys/Types/VehicleSeatPose.cs'),
    (Join-Path $repo 'GPhys/Types/Patches/PhysicsHandLocomotionPatch.cs'),
    (Join-Path $repo 'GPhys/Types/Objects/Ragdoll.cs'),
    (Join-Path $PSScriptRoot 'CarryFixtureBindings.cs'),
    (Join-Path $PSScriptRoot 'PropPickupRegression.cs') -Destination $assets
Get-ChildItem -LiteralPath (Join-Path $repo 'GPhys/Types/Gore') -Filter '*.cs' |
    Where-Object { $_.Name -notin 'GorillaGibber.cs', 'GibRigCosmetics.cs' } |
    Copy-Item -Destination $assets
$plugins = Join-Path $assets 'Plugins'
Copy-Item -LiteralPath $Harmony -Destination (Join-Path $plugins '0Harmony.dll')
Get-ChildItem -LiteralPath (Split-Path -Parent $Harmony) -Filter '*.dll' |
    Where-Object Name -match '^(MonoMod\..*|Mono\.Cecil.*)\.dll$' |
    Copy-Item -Destination $plugins
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{ dependencies = @{
    'com.unity.modules.animation' = '1.0.0'
    'com.unity.modules.audio' = '1.0.0'
    'com.unity.modules.imageconversion' = '1.0.0'
    'com.unity.modules.particlesystem' = '1.0.0'
    'com.unity.modules.physics' = '1.0.0'
} } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$log = Join-Path $project.FullName 'prop-pickup.log'
$result = Join-Path $project.FullName 'prop-pickup-result.txt'
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project.FullName),
    '-executeMethod', 'PropPickupRegressionSetup.Run', '-logFile', ('"{0}"' -f $log), '-job-worker-count', '2'
) -WindowStyle Hidden -PassThru
Write-Output "Prop pickup test project $($project.FullName)"
Wait-Process -InputObject $editor -Timeout 180
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Select-String -LiteralPath $log -Pattern '^PROP_PICKUP_PASS' | ForEach-Object Line
