# Build an instrumented DLL into a separate directory. Never install this DLL in a normal game.
param([Parameter(Mandatory)][string]$Lab)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (!(Test-Path -LiteralPath $Lab)) { New-Item -ItemType Directory -Path $Lab | Out-Null }
$Lab = (Resolve-Path $Lab).Path
$source = Get-Content -LiteralPath (Join-Path $repo 'GPhys/Types/TestMode.cs') -Raw
if (!$source.Contains('case "ping":')) { throw 'TestMode command switch not found.' }
$source.Replace('case "ping":', 'case "pair": result = GPhys.PhysNetwork.PhysNetworking.Pair(parts); break; case "ping":') |
    Set-Content -LiteralPath (Join-Path $Lab 'TestMode.cs')
$labXml = [Security.SecurityElement]::Escape($Lab)
$testXml = [Security.SecurityElement]::Escape($PSScriptRoot)
@"
<Project>
  <ItemGroup Condition="'`$(MSBuildProjectName)'=='GPhys'">
    <Compile Remove="Types/TestMode.cs" />
    <Compile Include="$labXml/TestMode.cs" />
    <Compile Include="$testXml/PairProbe.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $Lab 'probe.targets')
dotnet build (Join-Path $repo 'GPhys/GPhys.csproj') --no-restore -t:Compile -p:CustomAfterMicrosoftCommonTargets="$Lab/probe.targets" -p:IntermediateOutputPath="$Lab/obj/" -v:q
if ($LASTEXITCODE -ne 0) { throw 'Pair probe compilation failed.' }
Write-Output (Join-Path $Lab 'obj/GPhys.dll')
