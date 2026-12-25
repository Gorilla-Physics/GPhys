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
    $staged = Join-Path $editor 'VortigauntAssets.cs'
    $written = $false
    try {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VortigauntAssets.cs') -Destination $staged -Force
        $written = $true
        $log = Join-Path $env:TEMP ('GPhysVortigauntApply-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
        Write-Output "Authoring Vortigaunt assets in $UnityProject (log $log)"
        $process = Start-Process -FilePath $Unity -ArgumentList @(
            '-batchmode', '-quit', '-force-d3d11', '-projectPath', ('"{0}"' -f $UnityProject),
            '-executeMethod', 'VortigauntAssets.Apply', '-logFile', ('"{0}"' -f $log)
        ) -WindowStyle Hidden -PassThru
        Wait-Process -InputObject $process -Timeout 1200
        if (-not $process.HasExited) { throw "Authoring the Vortigaunt assets timed out. See $log." }
        if ($process.ExitCode -ne 0) { throw "Authoring the Vortigaunt assets failed. See $log." }
        Write-Output 'Vortigaunt assets authored.'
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
& (Join-Path $repo 'Tests/GoldSrcMaps/Run.ps1') -Vortigaunt -UnityProject $UnityProject -Unity $Unity @options
if ($LASTEXITCODE -ne 0) { throw 'The Vortigaunt check failed. See its log.' }
