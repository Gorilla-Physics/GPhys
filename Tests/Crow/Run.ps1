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

if (-not $SkipApply -and -not $ApplyOnly) {
    $required = @()
    foreach ($bird in 'Crow', 'Pigeon', 'Seagull') {
        $birdRoot = Join-Path $UnityProject "Assets/BundledAssets/GPhys/NPCs/$bird"
        if (Test-Path -LiteralPath $birdRoot) {
            $required += @(Get-ChildItem -LiteralPath $birdRoot -Recurse -File | Where-Object { $_.Extension -ne '.meta' } | ForEach-Object { $_.FullName })
        }
    }
    foreach ($extra in 'ministrider_shader.mat', 'ministrider_shader.shadergraph', 'MinistriderRealtimeLighting.hlsl') {
        $required += Join-Path $UnityProject "Assets/BundledAssets/GPhys/Models/hunter/$extra"
    }
    $tagged = $required.Count -ge 63
    foreach ($file in $required) {
        $meta = "$file.meta"
        if (-not (Test-Path -LiteralPath $meta) -or -not (Select-String -LiteralPath $meta -Pattern '^\s*assetBundleName: gphys\s*$' -Quiet)) { $tagged = $false; break }
    }
    if ($tagged) { $SkipApply = $true }
}
if (-not $SkipApply) {
    $editor = Join-Path $UnityProject 'Assets/Editor'
    if (-not (Test-Path -LiteralPath $editor -PathType Container)) { throw "No Assets/Editor in $UnityProject." }
    $staged = Join-Path $editor 'CrowAssets.cs'
    $existed = Test-Path -LiteralPath $staged -PathType Leaf
    $written = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CrowAssets.cs') -Destination $staged -Force
        $written = -not $existed
        $log = Join-Path $env:TEMP ('GPhysCrowApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Crow assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'CrowAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 1200
        if (-not $process.HasExited) { throw "Authoring the Crow assets timed out. See $log." }
        if ($process.ExitCode -ne 0) { throw "Authoring the Crow assets failed. See $log." }
        Write-Output 'Crow assets authored.'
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
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Crow -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Crow check failed. See its log.' }
