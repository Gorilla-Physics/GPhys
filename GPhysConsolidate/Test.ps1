$ErrorActionPreference = 'Stop'
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('GPhysConsolidateTest-' + [guid]::NewGuid().ToString('N'))
$projectFolder = New-Item -ItemType Directory -Path (Join-Path $fixture 'GPhys') -Force
$project = Join-Path $projectFolder.FullName 'GPhys.csproj'
$runner = Join-Path $PSScriptRoot 'Run.ps1'

function Assert-True([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Write-Fixture([string]$Name, [string]$Content) {
    [IO.File]::WriteAllText((Join-Path $projectFolder.FullName $Name), $Content.Replace("`r`n", "`n"), [Text.UTF8Encoding]::new($true))
}

function Get-SourceHashes {
    return (Get-ChildItem -LiteralPath $projectFolder.FullName -Filter '*.cs' |
        Sort-Object Name | ForEach-Object { $_.Name + ':' + (Get-FileHash -LiteralPath $_.FullName).Hash }) -join "`n"
}

function Run-Fixture {
    $output = & dotnet run --project $project --verbosity quiet
    Assert-True ($LASTEXITCODE -eq 0) 'Fixture failed to compile/run.'
    return ($output -join "`n")
}

& git -C $fixture init --quiet
Assert-True ($LASTEXITCODE -eq 0) 'Fixture Git initialization failed.'
[IO.File]::WriteAllText((Join-Path $fixture '.gitignore'), "bin/`nobj/`n")
[IO.File]::WriteAllText($project, @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
</Project>
'@)
Write-Fixture 'Sample.cs' @'
// GPhys - Gorilla Physics
// Obsolete header
using System;
using Text = System.Text.StringBuilder;
namespace Fixture
{
    public sealed partial class Sample
    {
        public static readonly int Main = Capture("main");
        private static int Capture(string name) { Order.Trace += name + ";"; return Order.Trace.Length; }
        public static string Format() => new Text(Order.Trace).ToString();
    }
}
'@
Write-Fixture 'Sample.Extra.cs' @'
using System;
using Text = System.Text.StringBuilder;
namespace Fixture
{
    public sealed partial class Sample
    {
        public static readonly int Extra = Capture("extra");
    }
    internal sealed class Helper { public string Value() => new Text("helper").ToString(); }
}
'@
Write-Fixture 'Program.cs' @'
using Fixture;
Console.WriteLine(Sample.Main + ":" + Sample.Extra + ":" + Sample.Format() + ":" + new Helper().Value() + ":" + new Compact().Get() +
    ":" + Fixture.Grouped.Pair.Describe() + ":" + new Fixture.Other.Third().Name());
namespace Fixture { internal static class Order { public static string Trace = ""; } }
'@
Write-Fixture 'Notice.cs' @'
// Copyright (C) Fixture Author
// Fixture attribution notice.
namespace Fixture { internal class Notice {} }
'@
Write-Fixture 'Compact.cs' @'
namespace Fixture { public partial class Compact { public string Get() => Make(); } }
'@
Write-Fixture 'Compact.Extra.cs' @'
using System.Text;
namespace Fixture { public partial class Compact { private string Make() => new StringBuilder("compact").ToString(); } }
'@

Write-Fixture 'GroupA.cs' @'
// GPhys - Gorilla Physics
using System;
using Random = System.Random;

namespace Fixture.Grouped
{
    /// <summary>drop doc</summary>
    public static partial class Pair
    {
        // drop line
        public static readonly string First = "first"; // drop trailing
        public static string Describe() => First + "|" + Second + "|" + Helper2.Value(/* drop inline */) + "|" + Slash + "|" + Block.Length/*drop tight*/.ToString();
        private const string Slash = "// keep // in string";
        private const string Block = @"keep


/* keep */";
    }
}
'@
Write-Fixture 'GroupB.cs' @'
using System.Text;
using Random = System.Random;

namespace Fixture.Grouped
{
    public static partial class Pair
    {
        /* drop block
           comment */

        public static readonly string Second = new StringBuilder(First).Append("-second").ToString();
    }

    internal static class Helper2
    {
        internal static string Value() => new Random(1).Next(0, 1).ToString();
    }
}
'@
Write-Fixture 'GroupC.cs' @'
namespace Fixture.Other
{
    // drop
    public sealed class Third { public string Name() => "third"; }
}
'@
New-Item -ItemType Directory -Path (Join-Path $fixture 'GPhysConsolidate') -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $fixture 'GPhysConsolidate/groups.json'), @'
[{ "output": "GPhys/Grouped.cs", "sources": ["GPhys/GroupB.cs", "GPhys/GroupA.cs", "GPhys/GroupC.cs"], "stripComments": true }]
'@)
$baseline = Run-Fixture
$before = Get-SourceHashes
$checkOutput = & $runner -Repository $fixture
Assert-True ($LASTEXITCODE -eq 1) 'Check mode should report pending changes.'
Assert-True ((Get-SourceHashes) -eq $before) 'Check mode modified source files.'

$applyOutput = & $runner -Repository $fixture -Apply
Assert-True ($LASTEXITCODE -eq 0) 'Apply mode failed.'
Assert-True (-not (Test-Path -LiteralPath (Join-Path $projectFolder.FullName 'Sample.Extra.cs'))) 'The obsolete fragment remains.'
Assert-True ((Run-Fixture) -eq $baseline) 'Member initialization order or helper behavior changed.'
$notices = Join-Path $projectFolder.FullName 'LICENSES/ThirdPartySourceNotices.txt'
Assert-True ((Get-Content -Raw -LiteralPath $notices).Contains('Fixture Author')) 'Third-party notice was lost.'
$bytes = [IO.File]::ReadAllBytes((Join-Path $projectFolder.FullName 'Sample.cs'))
Assert-True ($bytes[0] -eq 239 -and $bytes[1] -eq 187 -and $bytes[2] -eq 191) 'UTF-8 BOM was lost.'
Assert-True (-not [IO.File]::ReadAllText((Join-Path $projectFolder.FullName 'Sample.cs')).Contains("`r")) 'LF line endings changed.'
foreach ($name in 'GroupA.cs', 'GroupB.cs', 'GroupC.cs') {
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $projectFolder.FullName $name))) "The grouped source $name remains."
}
$groupedPath = Join-Path $projectFolder.FullName 'Grouped.cs'
$groupedBytes = [IO.File]::ReadAllBytes($groupedPath)
Assert-True ($groupedBytes[0] -eq 239 -and $groupedBytes[1] -eq 187 -and $groupedBytes[2] -eq 191) 'The grouped file lost the UTF-8 BOM.'
$groupedBody = ([IO.File]::ReadAllLines($groupedPath) | Select-Object -Skip 14) -join "`n"
Assert-True (-not $groupedBody.Contains('drop')) 'Comments remain in the grouped file.'
Assert-True ($groupedBody.Contains('"// keep // in string"') -and $groupedBody.Contains("keep`n`n`n/* keep */")) 'String contents changed while removing comments.'
Assert-True (-not $groupedBody.Contains('partial') -and $groupedBody.Contains('namespace Fixture.Other')) 'Partial classes or namespaces were not combined.'

$after = Get-SourceHashes
$checkOutput = & $runner -Repository $fixture
Assert-True ($LASTEXITCODE -eq 0) 'The result is not clean on a second check.'
$applyOutput = & $runner -Repository $fixture -Apply
Assert-True ($LASTEXITCODE -eq 0 -and (Get-SourceHashes) -eq $after) 'A second apply changed source files.'

Write-Fixture 'AnotherNotice.cs' @'
// Copyright (C) Second Fixture Author
namespace Fixture { internal class AnotherNotice {} }
'@
$applyOutput = & $runner -Repository $fixture -Apply
Assert-True ($LASTEXITCODE -eq 0) 'Appending notices failed.'
$noticeText = Get-Content -Raw -LiteralPath $notices
Assert-True ($noticeText.Contains('Fixture attribution notice.') -and $noticeText.Contains('Second Fixture Author')) 'Existing notices were overwritten.'

Write-Fixture 'Conflict.cs' @'
using Alias = System.String;
namespace Fixture { public partial class Conflict {} }
'@
Write-Fixture 'Conflict.Extra.cs' @'
using Alias = System.Int32;
namespace Fixture { public partial class Conflict {} }
'@
$beforeRejected = Get-SourceHashes
$previousPreference = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$rejected = & (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File $runner -Repository $fixture -Apply 2>&1
$ErrorActionPreference = $previousPreference
Assert-True ($LASTEXITCODE -ne 0) 'Conflicting aliases were accepted.'
Assert-True (($rejected -join "`n").Contains('Conflicting using aliases')) 'The alias check did not produce its expected diagnostic.'
Assert-True ((Get-SourceHashes) -eq $beforeRejected) 'A rejected merge modified source files.'

Write-Output "PASS: check/apply, file groups, comment removal, member order, helper types, headers, encoding, idempotence, retained notices, and rejection without changes. Fixture: $fixture"
