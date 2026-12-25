param(
    [string]$Wavs,
    [switch]$Update,
    [switch]$Verbose,
    [int]$Probe = -1
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$proj = Join-Path $PSScriptRoot 'SourceDspTests.csproj'

$arguments = @()
if ($Wavs) { $arguments += @('--wavs', $Wavs) }
if ($Update) { $arguments += '--update' }
if ($Verbose) { $arguments += '--verbose' }
if ($Probe -ge 0) { $arguments += @('--probe', $Probe) }

Write-Host "Running the Source DSP offline tests from $repo"

if ($arguments.Count -gt 0) {
    & dotnet run --project $proj -- @arguments
} else {
    & dotnet run --project $proj
}

exit $LASTEXITCODE
