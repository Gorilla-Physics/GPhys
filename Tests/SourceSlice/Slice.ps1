param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [string[]]$Keep = @(),
    [string[]]$Drop = @()
)

$ErrorActionPreference = 'Stop'
if (($Keep.Count -gt 0) -eq ($Drop.Count -gt 0)) { throw 'Pass either -Keep or -Drop.' }
$mode = if ($Keep.Count -gt 0) { '--keep' } else { '--drop' }
$names = (@($Keep) + @($Drop)) -join ','
& dotnet run --project (Join-Path $PSScriptRoot 'SourceSlice.csproj') --verbosity quiet -- $Source $Destination $mode $names | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Could not slice $Source." }
