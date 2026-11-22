// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

Require(args.Length is 2 or 3 && (args.Length == 2 || args[2] == "--apply"),
    "Use Run.ps1 to prepare the source inventory and compiler order; add -Apply to write changes.");
var repo = Path.GetFullPath(args[0]).TrimEnd(Path.DirectorySeparatorChar);
var task = Path.GetFullPath(args[1]);
var apply = args.Contains("--apply");
var files = File.ReadAllLines(Path.Combine(task, "sources.txt")).Where(p => !string.IsNullOrWhiteSpace(p))
    .Distinct().Where(p => File.Exists(Path.Combine(repo, p))).Order().ToArray();
Require(files.Length > 0, "No source files found.");
foreach (var path in files)
    Require(Path.GetFullPath(Path.Combine(repo, path)).StartsWith(repo + Path.DirectorySeparatorChar,
        StringComparison.OrdinalIgnoreCase), "Source path outside repository: " + path);
var originals = files.ToDictionary(p => p, p => File.ReadAllText(Path.Combine(repo, p)));
var roots = originals.ToDictionary(kv => kv.Key, kv => Parse(kv.Value));
var updated = new Dictionary<string, string>(originals);
var removed = new HashSet<string>();
var merged = new List<string>();
var compileItems = JsonDocument.Parse(File.ReadAllText(Path.Combine(task, "compile-items.json")))
    .RootElement.GetProperty("Items").GetProperty("Compile").EnumerateArray()
    .Select((e, i) => (Path: e.GetProperty("FullPath").GetString() ?? throw new InvalidOperationException("Compile item has no path."), Index: i))
    .ToDictionary(x => x.Path, x => x.Index, StringComparer.OrdinalIgnoreCase);
var groups = roots.SelectMany(kv => kv.Value.DescendantNodes().OfType<ClassDeclarationSyntax>()
    .Where(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)).Select(c => (Path: kv.Key, Class: c)))
    .GroupBy(x => string.Join(".", x.Class.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
        .Reverse().Select(n => n.Name.ToString()).Append(x.Class.Identifier.Text))).ToArray();

foreach (var group in groups)
{
    Require(group.All(p => compileItems.ContainsKey(Path.GetFullPath(Path.Combine(repo, p.Path)))),
        "Partial class is outside the GPhys project's Compile items: " + group.Key);
    var parts = group.OrderBy(p => compileItems[Path.GetFullPath(Path.Combine(repo, p.Path))]).ToArray();
    var main = parts.Single(p => Path.GetFileNameWithoutExtension(p.Path) == p.Class.Identifier.Text);
    var mainText = originals[main.Path];
    var newline = mainText.Contains("\r\n") ? "\r\n" : "\n";
    var bodies = new List<string>();
    var extraTypes = new List<MemberDeclarationSyntax>();
    var imports = roots[main.Path].Usings.Select(u => u.ToString()).ToHashSet();
    var additionalImports = new List<string>();

    foreach (var part in parts)
    {
        var root = roots[part.Path];
        var ns = part.Class.Parent as NamespaceDeclarationSyntax;
        Require(ns != null && ns.Usings.Count == 0 && root.Members.Count == 1 && root.Externs.Count == 0 &&
            ns.Members.OfType<ClassDeclarationSyntax>().Count(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)) == 1,
            "Unsupported namespace shape: " + part.Path);
        Require(!root.ContainsDiagnostics, "Syntax diagnostics in partial file: " + part.Path);
        Require(part.Class.TypeParameterList == null && part.Class.AttributeLists.Count == 0,
            "Unexpected partial attributes/generics: " + part.Path);
        Require(part.Path == main.Path || part.Class.BaseList == null, "Secondary base list: " + part.Path);
        Require(part.Class.Modifiers.ToString() == main.Class.Modifiers.ToString(), "Different modifiers: " + part.Path);
        var directives = root.DescendantTrivia(descendIntoTrivia: true).Where(t => t.IsDirective).Select(t => t.ToString()).ToArray();
        Require(directives.All(d => d == "#pragma warning disable 1591"), "Unexpected directives: " + part.Path);
        Require(directives.SequenceEqual(roots[main.Path].DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsDirective).Select(t => t.ToString())), "Different directive scopes: " + part.Path);
        foreach (var use in root.Usings)
            if (imports.Add(use.ToString())) additionalImports.Add(use.ToString());

        var body = originals[part.Path][part.Class.OpenBraceToken.Span.End..part.Class.CloseBraceToken.SpanStart]
            .Trim('\r', '\n').TrimEnd();
        if (part.Path != main.Path)
        {
            Require(!part.Class.GetLeadingTrivia().Any(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) ||
                t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)),
                "Secondary class has documentation that requires manual merging: " + part.Path);
            extraTypes.AddRange(ns.Members.Where(m => m != part.Class));
            var comments = part.Class.GetLeadingTrivia().Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia)).ToArray();
            if (comments.Length > 0)
            {
                var indent = body[..(body.Length - body.TrimStart(' ', '\t').Length)];
                body = string.Join(newline, comments.Select(c => indent + c.ToString())) + newline + body;
            }
        }
        bodies.Add(NormalizeLines(body, newline));
    }

    var aliases = parts.SelectMany(p => roots[p.Path].Usings).Where(u => u.Alias != null)
        .GroupBy(u => u.Alias!.Name.Identifier.ValueText);
    Require(aliases.All(g => g.Select(u => u.ToString()).Distinct().Count() == 1), "Conflicting using aliases: " + group.Key);

    // Preserve the original compiler order, including field initializers across fragments.
    var closeLineStart = mainText.LastIndexOf('\n', main.Class.CloseBraceToken.SpanStart - 1) + 1;
    var closeIndent = Regex.Match(mainText[closeLineStart..main.Class.CloseBraceToken.SpanStart], @"^[ \t]*").Value;
    var edits = new List<(int Start, int Length, string Text)>
    {
        (main.Class.OpenBraceToken.Span.End,
            main.Class.CloseBraceToken.SpanStart - main.Class.OpenBraceToken.Span.End,
            newline + string.Join(newline + newline, bodies) + newline + closeIndent)
    };
    var partialToken = main.Class.Modifiers.Single(t => t.IsKind(SyntaxKind.PartialKeyword));
    edits.Add((partialToken.SpanStart, partialToken.FullSpan.End - partialToken.SpanStart, ""));
    if (additionalImports.Count > 0)
    {
        var mainRoot = roots[main.Path];
        edits.Add(mainRoot.Usings.Count > 0
            ? (mainRoot.Usings.Last().Span.End, 0, newline + string.Join(newline, additionalImports))
            : (mainRoot.Members[0].SpanStart, 0, string.Join(newline, additionalImports) + newline + newline));
    }
    if (extraTypes.Count > 0)
    {
        var mainNamespace = (NamespaceDeclarationSyntax)main.Class.Parent!;
        edits.Add((mainNamespace.CloseBraceToken.SpanStart, 0, newline + string.Join(newline + newline,
            extraTypes.Select(m => NormalizeLines(m.ToFullString().Trim('\r', '\n').TrimEnd(), newline))) + newline));
    }
    foreach (var edit in edits.OrderByDescending(e => e.Start))
        mainText = mainText.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Text);

    var resultRoot = Parse(mainText);
    var resultClass = resultRoot.DescendantNodes().OfType<ClassDeclarationSyntax>()
        .Single(c => c.Identifier.Text == main.Class.Identifier.Text);
    Require(!resultRoot.ContainsDiagnostics, "Merged syntax diagnostics: " + main.Path);
    Require(parts.SelectMany(p => p.Class.Members).Select(Tokens)
        .SequenceEqual(resultClass.Members.Select(Tokens)), "Member changes detected: " + main.Path);
    Require(resultRoot.Usings.Select(u => u.ToString()).ToHashSet().SetEquals(imports), "Import mismatch: " + main.Path);
    var expectedHelpers = ((NamespaceDeclarationSyntax)main.Class.Parent!).Members.Where(m => m != main.Class)
        .Concat(extraTypes).Select(Tokens);
    Require(expectedHelpers.SequenceEqual(((NamespaceDeclarationSyntax)resultClass.Parent!).Members
        .Where(m => m != resultClass).Select(Tokens)), "Helper type mismatch: " + main.Path);
    updated[main.Path] = mainText;
    foreach (var part in parts.Where(p => p.Path != main.Path))
    {
        updated.Remove(part.Path);
        removed.Add(part.Path);
    }
    merged.Add(main.Path);
    Console.WriteLine($"Merged {group.Key}: {parts.Length} files, {resultClass.Members.Count} members -> {main.Path}");
}

const string header = """
// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.
""";
var thirdPartyNotices = new List<string>();
var headerChanges = 0;
foreach (var path in updated.Keys.ToArray())
{
    var before = updated[path];
    var newline = before.Contains("\r\n") ? "\r\n" : "\n";
    var expected = NormalizeLines(header, newline);
    if (before.StartsWith(expected + newline)) continue;
    var body = before.TrimStart('\r', '\n', ' ', '\t');
    var commentMatch = Regex.Match(body, @"\A(?://[^\r\n]*(?:\r?\n|$))+");
    if (commentMatch.Success)
    {
        var old = commentMatch.Value;
        if (old.StartsWith("// GPhys") || old.Contains("<auto-generated>") ||
            old.Contains("Copyright") || old.Contains("Written by"))
        {
            if (!old.StartsWith("// GPhys") && (old.Contains("Copyright") || old.Contains("Written by")))
                thirdPartyNotices.Add(path + "\n\n" + Regex.Replace(old, @"(?m)^// ?", "").TrimEnd());
            body = body[commentMatch.Length..].TrimStart('\r', '\n');
        }
    }
    var after = expected + newline + newline + body;
    Require(Tokens(Parse(before)) == Tokens(Parse(after)), "Header changed code tokens: " + path);
    var beforeDisabled = Parse(before).DescendantTrivia().Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia)).Select(t => t.ToString());
    var afterDisabled = Parse(after).DescendantTrivia().Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia)).Select(t => t.ToString());
    Require(beforeDisabled.SequenceEqual(afterDisabled), "Header changed inactive code: " + path);
    updated[path] = after;
    headerChanges++;
}

foreach (var pair in updated)
{
    Require(NormalizeLines(pair.Value, "\n").StartsWith(header + "\n"), "Incorrect header: " + pair.Key);
    Require(!Parse(pair.Value).DescendantNodes().OfType<ClassDeclarationSyntax>()
        .Any(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)), "Remaining partial class: " + pair.Key);
}
var changed = updated.Where(kv => originals[kv.Key] != kv.Value).ToArray();
var report = new { OriginalFiles = originals.Count, RemainingFiles = updated.Count, MergedTypes = merged.Count,
    HeaderChanges = headerChanges, ModifiedFiles = changed.Length, Removed = removed.Order().ToArray(), Merged = merged };
File.WriteAllText(Path.Combine(task, "report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Validated {updated.Count} headers; {groups.Length} merged types; {removed.Count} obsolete fragments; {headerChanges} header updates; {changed.Length} changed files.");

if (apply)
{
    var affectedPaths = changed.Select(kv => kv.Key).Concat(removed).ToArray();
    foreach (var path in affectedPaths)
        Require(File.ReadAllText(Path.Combine(repo, path)) == originals[path], "Source changed during planning: " + path);
    foreach (var path in affectedPaths)
    {
        var backup = Path.Combine(task, "original", path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        Require(!File.Exists(backup), "Backup already exists; refusing to overwrite: " + backup);
        File.Copy(Path.Combine(repo, path), backup);
    }
    foreach (var pair in changed)
    {
        var path = Path.Combine(repo, pair.Key);
        var bytes = File.ReadAllBytes(path);
        var bom = bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf });
        File.WriteAllText(path, pair.Value, new UTF8Encoding(bom));
    }
    // Every deleted fragment has been backed up and its members verified in the merged class.
    foreach (var relative in removed)
    {
        var path = Path.GetFullPath(Path.Combine(repo, relative));
        Require(path.StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Path outside repository");
        File.Delete(path);
    }
    if (thirdPartyNotices.Count > 0)
    {
        var notices = Path.Combine(repo, "GPhys", "LICENSES", "ThirdPartySourceNotices.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(notices)!);
        if (File.Exists(notices))
            File.Copy(notices, Path.Combine(task, "ThirdPartySourceNotices.original.txt"));
        else
            File.WriteAllText(notices, "Third-party source notices\n\n" +
                "Original attribution and license notices retained from the source files listed below.\n");
        File.AppendAllText(notices, "\n" + string.Join("\n\n" + new string('=', 80) + "\n\n", thirdPartyNotices) + "\n");
    }
    Console.WriteLine("Applied changes; original source bytes backed up in " + Path.Combine(task, "original"));
}
else
{
    Console.WriteLine("Check only; no source files changed. Use -Apply to write these changes.");
    Environment.ExitCode = changed.Length > 0 || removed.Count > 0 ? 1 : 0;
}

static CompilationUnitSyntax Parse(string text) => CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();
static string Tokens(SyntaxNode node) => string.Join("\0", node.DescendantTokens().Select(t => t.RawKind + ":" + t.Text));
static string NormalizeLines(string text, string newline) => text.Replace("\r\n", "\n").Replace("\n", newline);
static void Require([DoesNotReturnIf(false)] bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
