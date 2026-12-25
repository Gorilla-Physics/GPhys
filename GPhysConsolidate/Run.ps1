param(
    [switch]$Apply,
    [switch]$GroupsOnly,
    [string]$Repository = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath $Repository).Path
$project = Join-Path $repo 'GPhys/GPhys.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
    throw "GPhys project not found at $project."
}

$taskDirectory = Join-Path ([IO.Path]::GetTempPath()) ('GPhysConsolidate-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $taskDirectory | Out-Null
Write-Output "Report and backups: $taskDirectory"

$sources = & git -C $repo -c core.quotepath=false ls-files --cached --others --exclude-standard -- '*.cs'
if ($LASTEXITCODE -ne 0) { throw 'Could not list repository source files.' }
[IO.File]::WriteAllLines((Join-Path $taskDirectory 'sources.txt'), [string[]]$sources)

$compileItems = & dotnet msbuild $project -getItem:Compile
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the GPhys Compile items.' }
[IO.File]::WriteAllLines((Join-Path $taskDirectory 'compile-items.json'), [string[]]$compileItems)

$groups = Join-Path $repo 'GPhysConsolidate/groups.json'
if (Test-Path -LiteralPath $groups -PathType Leaf) {
    Copy-Item -LiteralPath $groups -Destination (Join-Path $taskDirectory 'groups.json')
}

$arguments = @($repo, $taskDirectory)
if ($Apply) { $arguments += '--apply' }
if ($GroupsOnly) { $arguments += '--groups-only' }
& dotnet run --project (Join-Path $PSScriptRoot 'GPhysConsolidate.csproj') -- @arguments
exit $LASTEXITCODE
