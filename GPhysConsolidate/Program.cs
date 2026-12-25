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

Require(args.Length >= 2 && args.Skip(2).All(a => a is "--apply" or "--groups-only") && args.Skip(2).Distinct().Count() == args.Length - 2,
    "Use Run.ps1 to prepare the source inventory and compiler order; add -Apply to write changes and -GroupsOnly to limit them to groups.json.");
var repo = Path.GetFullPath(args[0]).TrimEnd(Path.DirectorySeparatorChar);
var task = Path.GetFullPath(args[1]);
var apply = args.Contains("--apply");
var groupsOnly = args.Contains("--groups-only");
var files = File.ReadAllLines(Path.Combine(task, "sources.txt")).Where(p => !string.IsNullOrWhiteSpace(p))
    .Distinct().Where(p => File.Exists(Path.Combine(repo, p))).Order().ToArray();
Require(files.Length > 0, "No source files found.");
foreach (var path in files)
    Require(Path.GetFullPath(Path.Combine(repo, path)).StartsWith(repo + Path.DirectorySeparatorChar,
        StringComparison.OrdinalIgnoreCase), "Source path outside repository: " + path);
var originals = files.ToDictionary(p => p, p => File.ReadAllText(Path.Combine(repo, p)));
var updated = new Dictionary<string, string>(originals);
var removed = new HashSet<string>();
var merged = new List<string>();
var compileItems = JsonDocument.Parse(File.ReadAllText(Path.Combine(task, "compile-items.json")))
    .RootElement.GetProperty("Items").GetProperty("Compile").EnumerateArray()
    .Select((e, i) => (Path: e.GetProperty("FullPath").GetString() ?? throw new InvalidOperationException("Compile item has no path."), Index: i))
    .ToDictionary(x => x.Path, x => x.Index, StringComparer.OrdinalIgnoreCase);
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
var groupConfig = Path.Combine(task, "groups.json");
var groupSpecs = File.Exists(groupConfig)
    ? JsonSerializer.Deserialize<GroupSpec[]>(File.ReadAllText(groupConfig), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []
    : [];
var newFileBoms = new Dictionary<string, bool>();
var grouped = new List<string>();
var stripOnly = groupSpecs.Where(g => g.StripComments && g.Sources.Length == 1 && g.Sources[0].Replace('\\', '/') == g.Output.Replace('\\', '/'))
    .Select(g => g.Output.Replace('\\', '/')).ToHashSet();
foreach (var spec in groupSpecs)
{
    var output = spec.Output.Replace('\\', '/');
    if (stripOnly.Contains(output))
    {
        Require(updated.ContainsKey(output), "Missing group source: " + output);
        var original = updated[output];
        var notice = Regex.Match(original.TrimStart('\uFEFF', '\r', '\n', ' ', '\t'), @"\A(?://[^\r\n]*(?:\r?\n|$))+").Value;
        if (!notice.StartsWith("// GPhys") && (notice.Contains("Copyright") || notice.Contains("Written by")))
            thirdPartyNotices.Add(output + "\n\n" + Regex.Replace(notice, @"(?m)^// ?", "").TrimEnd());
        var lineEnding = original.Contains("\r\n") ? "\r\n" : "\n";
        updated[output] = StripComments(NormalizeLines(original, lineEnding), output).TrimStart('\r', '\n');
        grouped.Add(output);
        Console.WriteLine($"Stripped {output}");
        continue;
    }
    var outputFull = Path.GetFullPath(Path.Combine(repo, output));
    Require(outputFull.StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && output.EndsWith(".cs"),
        "Group output outside repository: " + output);
    var sources = spec.Sources.Select(s => s.Replace('\\', '/')).Distinct().ToList();
    Require(sources.Count > 0, "Group has no sources: " + output);
    var present = sources.Where(updated.ContainsKey).ToList();
    if (!updated.ContainsKey(output))
        Require(present.Count == sources.Count, "Missing group sources for " + output + ": " + string.Join(", ", sources.Except(present)));
    else if (!present.Contains(output))
        present.Insert(0, output);
    foreach (var source in present)
        Require(compileItems.ContainsKey(Path.GetFullPath(Path.Combine(repo, source))), "Group source is outside the GPhys project's Compile items: " + source);
    var newline = updated[present[0]].Contains("\r\n") ? "\r\n" : "\n";
    if (spec.StripComments)
        foreach (var source in present)
        {
            var notice = Regex.Match(updated[source].TrimStart('﻿', '\r', '\n', ' ', '\t'), @"\A(?://[^\r\n]*(?:\r?\n|$))+").Value;
            if (!notice.StartsWith("// GPhys") && (notice.Contains("Copyright") || notice.Contains("Written by")))
                thirdPartyNotices.Add(source + "\n\n" + Regex.Replace(notice, @"(?m)^// ?", "").TrimEnd());
        }
    var texts = present.Select(p => NormalizeLines(updated[p], newline)).Select((t, i) => spec.StripComments ? StripComments(t, present[i]) : t).ToList();
    var externalPartials = updated.Where(kv => !present.Contains(kv.Key)).SelectMany(kv => Parse(kv.Value).DescendantNodes()
        .OfType<ClassDeclarationSyntax>().Where(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)).Select(PartialKey)).ToHashSet();
    var combined = CombineFiles(present, texts, newline, header, externalPartials,
        present.Select(p => compileItems[Path.GetFullPath(Path.Combine(repo, p))]).ToArray());
    if (spec.StripComments)
        combined = CollapseBlankLines(combined);
    var body = Parse(combined[NormalizeLines(header, newline).Length..]);
    Require(!spec.StripComments || !body.DescendantTrivia(descendIntoTrivia: true).Any(t => IsComment(t) || IsRegion(t)), "Comments or regions remain in " + output);
    if (!updated.ContainsKey(output))
        newFileBoms[output] = File.ReadAllBytes(Path.Combine(repo, present[0])).AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf });
    foreach (var source in present.Where(p => p != output))
    {
        updated.Remove(source);
        removed.Add(source);
    }
    updated[output] = combined;
    compileItems.TryAdd(outputFull, compileItems[Path.GetFullPath(Path.Combine(repo, present[0]))]);
    grouped.Add(output);
    Console.WriteLine($"Grouped {present.Count} files -> {output}{(spec.StripComments ? " (comments removed)" : "")}");
}

var current = updated.ToDictionary(kv => kv.Key, kv => Parse(kv.Value));
var groups = current.SelectMany(kv => kv.Value.DescendantNodes().OfType<ClassDeclarationSyntax>()
    .Where(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)).Select(c => (Path: kv.Key, Class: c)))
    .GroupBy(x => PartialKey(x.Class)).Where(g => !groupsOnly || g.Any(p => grouped.Contains(p.Path) && !stripOnly.Contains(p.Path))).ToArray();
var skipped = new HashSet<string>();

foreach (var group in groups)
{
    if (!group.All(p => compileItems.ContainsKey(Path.GetFullPath(Path.Combine(repo, p.Path)))))
    {
        skipped.Add(group.Key);
        Console.WriteLine($"Skipped {group.Key}: fragments are compiled separately outside the GPhys project.");
        continue;
    }
    if (!groupsOnly && group.Any(p => current[p.Path].DescendantTrivia(descendIntoTrivia: true)
        .Any(t => t.IsDirective && t.ToString() != "#pragma warning disable 1591")))
    {
        skipped.Add(group.Key);
        Console.WriteLine($"Skipped {group.Key}: has regions or other directives, so it stays split.");
        continue;
    }
    if (group.Count(p => Path.GetFileNameWithoutExtension(p.Path) == p.Class.Identifier.Text) != 1)
    {
        skipped.Add(group.Key);
        Console.WriteLine($"Skipped {group.Key}: no single file named after the class to merge into.");
        continue;
    }
    var parts = group.OrderBy(p => compileItems[Path.GetFullPath(Path.Combine(repo, p.Path))]).ToArray();
    var main = parts.Single(p => Path.GetFileNameWithoutExtension(p.Path) == p.Class.Identifier.Text);
    var mainText = updated[main.Path];
    var newline = mainText.Contains("\r\n") ? "\r\n" : "\n";
    var bodies = new List<string>();
    var extraTypes = new List<MemberDeclarationSyntax>();
    var imports = current[main.Path].Usings.Select(u => u.ToString()).ToHashSet();
    var additionalImports = new List<string>();

    foreach (var part in parts)
    {
        var root = current[part.Path];
        var ns = part.Class.Parent as NamespaceDeclarationSyntax;
        Require(ns != null && ns.Usings.Count == 0 && root.Members.Count == 1 && root.Externs.Count == 0 &&
            ns.Members.OfType<ClassDeclarationSyntax>().Count(c => c.Modifiers.Any(SyntaxKind.PartialKeyword)) == 1,
            "Unsupported namespace shape: " + part.Path);
        Require(!root.ContainsDiagnostics, "Syntax diagnostics in partial file: " + part.Path);
        Require(part.Class.TypeParameterList == null && (part.Path == main.Path || part.Class.AttributeLists.Count == 0),
            "Unexpected partial attributes/generics: " + part.Path);
        Require(part.Path == main.Path || part.Class.BaseList == null, "Secondary base list: " + part.Path);
        Require(part.Class.Modifiers.ToString() == main.Class.Modifiers.ToString(), "Different modifiers: " + part.Path);
        var directives = root.DescendantTrivia(descendIntoTrivia: true).Where(t => t.IsDirective).Select(t => t.ToString()).ToArray();
        Require(directives.All(d => d == "#pragma warning disable 1591"), "Unexpected directives: " + part.Path);
        Require(directives.SequenceEqual(current[main.Path].DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsDirective).Select(t => t.ToString())), "Different directive scopes: " + part.Path);
        foreach (var use in root.Usings)
            if (imports.Add(use.ToString())) additionalImports.Add(use.ToString());

        var body = updated[part.Path][part.Class.OpenBraceToken.Span.End..part.Class.CloseBraceToken.SpanStart]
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

    var aliases = parts.SelectMany(p => current[p.Path].Usings).Where(u => u.Alias != null)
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
        var mainRoot = current[main.Path];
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

var headerChanges = 0;
foreach (var path in updated.Keys.Where(p => !groupsOnly || grouped.Contains(p)).ToArray())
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

foreach (var pair in updated.Where(kv => !groupsOnly || grouped.Contains(kv.Key)))
{
    Require(NormalizeLines(pair.Value, "\n").StartsWith(header + "\n"), "Incorrect header: " + pair.Key);
    Require(!Parse(pair.Value).DescendantNodes().OfType<ClassDeclarationSyntax>()
        .Any(c => c.Modifiers.Any(SyntaxKind.PartialKeyword) && !skipped.Contains(PartialKey(c))) || stripOnly.Contains(pair.Key), "Remaining partial class: " + pair.Key);
}
var changed = updated.Where(kv => !originals.TryGetValue(kv.Key, out var original) || original != kv.Value).ToArray();
var report = new { OriginalFiles = originals.Count, RemainingFiles = updated.Count, MergedTypes = merged.Count,
    HeaderChanges = headerChanges, ModifiedFiles = changed.Length, Removed = removed.Order().ToArray(), Merged = merged,
    Grouped = grouped, Skipped = skipped.Order().ToArray() };
File.WriteAllText(Path.Combine(task, "report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Validated {updated.Count} headers; {groups.Length} merged types; {removed.Count} obsolete fragments; {headerChanges} header updates; {changed.Length} changed files.");

if (apply)
{
    var affectedPaths = changed.Select(kv => kv.Key).Concat(removed).ToArray();
    foreach (var path in affectedPaths)
        Require(originals.TryGetValue(path, out var original)
            ? File.ReadAllText(Path.Combine(repo, path)) == original
            : !File.Exists(Path.Combine(repo, path)), "Source changed during planning: " + path);
    foreach (var path in affectedPaths.Where(originals.ContainsKey))
    {
        var backup = Path.Combine(task, "original", path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        Require(!File.Exists(backup), "Backup already exists; refusing to overwrite: " + backup);
        File.Copy(Path.Combine(repo, path), backup);
    }
    foreach (var pair in changed)
    {
        var path = Path.Combine(repo, pair.Key);
        var bom = File.Exists(path)
            ? File.ReadAllBytes(path).AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf })
            : newFileBoms.GetValueOrDefault(pair.Key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, pair.Value, new UTF8Encoding(bom));
    }
    // Every deleted fragment has been backed up and its members verified in the merged class.
    foreach (var relative in removed)
    {
        var path = Path.GetFullPath(Path.Combine(repo, relative));
        Require(path.StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Path outside repository");
        File.Delete(path);
        var folder = Path.GetDirectoryName(path)!;
        if (folder.StartsWith(repo + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !Directory.EnumerateFileSystemEntries(folder).Any())
            Directory.Delete(folder);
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

static string PartialKey(ClassDeclarationSyntax c) => string.Join(".", c.Ancestors()
    .Where(a => a is BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax).Reverse()
    .Select(a => a is BaseNamespaceDeclarationSyntax n ? n.Name.ToString() : ((TypeDeclarationSyntax)a).Identifier.Text)
    .Append(c.Identifier.Text));

static bool IsComment(SyntaxTrivia t) => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia) ||
    t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);

static bool IsRegion(SyntaxTrivia t) => t.IsKind(SyntaxKind.RegionDirectiveTrivia) || t.IsKind(SyntaxKind.EndRegionDirectiveTrivia);

static string StripComments(string text, string path)
{
    var root = Parse(text);
    Require(!root.ContainsDiagnostics, "Syntax diagnostics in group source: " + path);
    Require(!root.DescendantTrivia(descendIntoTrivia: true).Any(t => t.IsKind(SyntaxKind.DisabledTextTrivia)),
        "Inactive code needs manual comment removal: " + path);
    var ranges = new List<(int Start, int End, bool Space)>();
    foreach (var span in root.DescendantTrivia().Where(IsComment).Select(t => t.FullSpan))
    {
        int start = span.Start, end = span.End;
        var lineStart = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var alone = text.AsSpan(lineStart, start - lineStart).IsWhiteSpace();
        var contentEnd = end;
        while (contentEnd > start && text[contentEnd - 1] is '\r' or '\n') contentEnd--;
        var next = contentEnd;
        while (next < text.Length && text[next] is ' ' or '\t') next++;
        var atLineEnd = next == text.Length || text[next] is '\r' or '\n';
        if (alone && atLineEnd)
        {
            var lineEnd = next == text.Length ? next : text[next] == '\r' && next + 1 < text.Length && text[next + 1] == '\n' ? next + 2 : next + 1;
            ranges.Add((lineStart, Math.Max(lineEnd, end), false));
        }
        else if (atLineEnd)
        {
            var from = start;
            while (from > lineStart && text[from - 1] is ' ' or '\t') from--;
            ranges.Add((from, next, false));
        }
        else if (alone)
            ranges.Add((start, next, false));
        else
        {
            var spaceBefore = char.IsWhiteSpace(text[start - 1]);
            static bool Word(char c) => char.IsLetterOrDigit(c) || c is '_' or '@';
            static bool Operator(char c) => "+-*/%<>=!&|^?:".Contains(c);
            var before = text[start - 1];
            var after = text[contentEnd];
            ranges.Add((start, spaceBefore ? next : contentEnd,
                !spaceBefore && ((Word(before) && Word(after)) || (Operator(before) && Operator(after)))));
        }
    }
    foreach (var region in root.DescendantTrivia(descendIntoTrivia: true).Where(IsRegion))
    {
        var lineStart = region.FullSpan.Start == 0 ? 0 : text.LastIndexOf('\n', region.FullSpan.Start - 1) + 1;
        var lineEnd = text.IndexOf('\n', region.FullSpan.End - 1 < 0 ? 0 : region.FullSpan.End - 1);
        ranges.Add((lineStart, lineEnd < 0 ? text.Length : lineEnd + 1, false));
    }
    var builder = new StringBuilder();
    var position = 0;
    foreach (var range in ranges.OrderBy(r => r.Start))
    {
        if (range.Start < position)
        {
            position = Math.Max(position, range.End);
            continue;
        }
        builder.Append(text, position, range.Start - position);
        if (range.Space) builder.Append(' ');
        position = range.End;
    }
    builder.Append(text, position, text.Length - position);
    var result = CollapseBlankLines(builder.ToString());
    Require(Tokens(root) == Tokens(Parse(result)), "Comment removal changed code tokens: " + path);
    Require(!Parse(result).DescendantTrivia(descendIntoTrivia: true).Any(IsComment), "Comments remain in " + path);
    Require(!Parse(result).DescendantTrivia(descendIntoTrivia: true).Any(IsRegion), "Regions remain in " + path);
    return result;
}

static string CollapseBlankLines(string text)
{
    var root = Parse(text);
    var locked = root.DescendantTokens().Where(t => t.Span.Length > 0 && text.AsSpan(t.SpanStart, t.Span.Length).Contains('\n')).Select(t => t.Span)
        .Concat(root.DescendantTrivia(descendIntoTrivia: true).Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia)).Select(t => t.Span)).ToArray();
    bool Locked(int lineStart) => lineStart > 0 && locked.Any(s => s.Start <= lineStart - 1 && lineStart - 1 < s.End);
    var lines = new List<(int Start, string Text)>();
    for (var position = 0; ;)
    {
        var newline = text.IndexOf('\n', position);
        var end = newline < 0 ? text.Length : newline + 1;
        lines.Add((position, text[position..end]));
        if (newline < 0) break;
        position = end;
    }
    var kept = new List<string>();
    for (var i = 0; i < lines.Count; i++)
    {
        var (start, line) = lines[i];
        if (line.Length > 0 && line.Trim().Length == 0 && !Locked(start))
        {
            var following = lines.Skip(i + 1).FirstOrDefault(l => l.Text.Trim().Length > 0);
            if (kept.Count == 0 || kept[^1].Trim().Length == 0 || kept[^1].TrimEnd().EndsWith('{') ||
                (following.Text != null && following.Text.TrimStart().StartsWith('}') && !Locked(following.Start)))
                continue;
        }
        kept.Add(line);
    }
    return string.Concat(kept);
}

static string CombineFiles(IReadOnlyList<string> paths, IReadOnlyList<string> texts, string newline, string header, ISet<string> externalPartials,
    IReadOnlyList<int> compileOrder)
{
    var usings = new List<UsingDirectiveSyntax>();
    var namespaces = new List<(string Name, List<GroupEntry> Entries)>();
    for (var i = 0; i < paths.Count; i++)
    {
        var text = texts[i];
        var root = Parse(text);
        Require(!root.ContainsDiagnostics, "Syntax diagnostics in group source: " + paths[i]);
        Require(root.Externs.Count == 0 && root.AttributeLists.Count == 0 && root.Usings.All(u => u.GlobalKeyword.IsKind(SyntaxKind.None)),
            "Unsupported file-level declarations: " + paths[i]);
        Require(!root.DescendantTrivia(descendIntoTrivia: true).Any(t => t.IsDirective || t.IsKind(SyntaxKind.DisabledTextTrivia)),
            "Preprocessor directives need manual grouping: " + paths[i]);
        Require(root.Members.All(m => m is NamespaceDeclarationSyntax ns && ns.Usings.Count == 0 && ns.Externs.Count == 0),
            "Group sources need block namespaces without inner usings: " + paths[i]);
        usings.AddRange(root.Usings);
        foreach (var ns in root.Members.Cast<NamespaceDeclarationSyntax>())
        {
            var name = ns.Name.ToString();
            var entries = namespaces.FirstOrDefault(n => n.Name == name).Entries;
            if (entries == null)
            {
                entries = [];
                namespaces.Add((name, entries));
            }
            foreach (var member in ns.Members)
            {
                var key = member is ClassDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.PartialKeyword) ? PartialKey(c) : null;
                var existing = key == null ? null : entries.FirstOrDefault(e => e.Key == key);
                if (existing == null)
                {
                    entries.Add(new GroupEntry(key, [(member, text, compileOrder[i])]));
                    continue;
                }
                var part = (ClassDeclarationSyntax)member;
                var mainClass = (ClassDeclarationSyntax)existing.Parts[0].Member;
                Require(part.BaseList == null && part.AttributeLists.Count == 0 && part.TypeParameterList == null &&
                    part.ConstraintClauses.Count == 0 && mainClass.TypeParameterList == null,
                    "Secondary partial declaration needs manual merging: " + key + " in " + paths[i]);
                Require(part.Modifiers.ToString() == mainClass.Modifiers.ToString(), "Different modifiers: " + key + " in " + paths[i]);
                Require(!part.GetLeadingTrivia().Any(IsComment), "Secondary partial declaration has comments: " + key + " in " + paths[i]);
                existing.Parts.Add((member, text, compileOrder[i]));
            }
        }
    }

    static string Import(UsingDirectiveSyntax u) => u.WithoutTrivia().NormalizeWhitespace().ToFullString();
    foreach (var alias in usings.Where(u => u.Alias != null).GroupBy(u => u.Alias!.Name.Identifier.ValueText))
        Require(alias.Select(u => u.NamespaceOrType.ToString()).Distinct().Count() == 1, "Conflicting using aliases: " + alias.Key);
    var imports = usings.Select(Import).Distinct()
        .OrderBy(u => u.StartsWith("using static ") ? 1 : u.Contains(" = ") ? 2 : 0)
        .ThenBy(u => u is "using System;" || u.StartsWith("using System.") ? 0 : 1)
        .ThenBy(u => u.TrimEnd(';'), StringComparer.Ordinal).ToList();

    var builder = new StringBuilder(NormalizeLines(header, newline)).Append(newline).Append(newline);
    if (imports.Count > 0)
        builder.Append(string.Join(newline, imports)).Append(newline).Append(newline);
    builder.Append(string.Join(newline + newline, namespaces.Select(n => "namespace " + n.Name + newline + "{" + newline +
        string.Join(newline + newline, n.Entries.Select(e => RenderEntry(e, newline, externalPartials))) + newline + "}")));
    builder.Append(newline);
    var result = builder.ToString();

    var resultRoot = Parse(result);
    Require(!resultRoot.ContainsDiagnostics, "Grouped syntax diagnostics: " + paths[0]);
    Require(resultRoot.Usings.Select(Import).SequenceEqual(imports), "Import mismatch: " + paths[0]);
    var resultNamespaces = resultRoot.Members.Cast<NamespaceDeclarationSyntax>().ToArray();
    Require(resultNamespaces.Select(n => n.Name.ToString()).SequenceEqual(namespaces.Select(n => n.Name)), "Namespace mismatch: " + paths[0]);
    static string Signature(ClassDeclarationSyntax c, bool dropPartial) => string.Join("|",
        string.Join("\0", c.AttributeLists.Select(Tokens)),
        string.Join(" ", c.Modifiers.Where(t => !(dropPartial && t.IsKind(SyntaxKind.PartialKeyword))).Select(t => t.Text)),
        c.Identifier.Text, c.TypeParameterList is { } types ? Tokens(types) : "", c.BaseList is { } bases ? Tokens(bases) : "",
        string.Join("\0", c.ConstraintClauses.Select(Tokens)));
    for (var n = 0; n < namespaces.Count; n++)
    {
        var entries = namespaces[n].Entries;
        var members = resultNamespaces[n].Members;
        Require(members.Count == entries.Count, "Type count mismatch in " + namespaces[n].Name);
        for (var m = 0; m < entries.Count; m++)
        {
            var entry = entries[m];
            if (entry.Key == null)
            {
                Require(Tokens(members[m]) == Tokens(entry.Parts[0].Member), "Type changed: " + namespaces[n].Name);
                continue;
            }
            var resultClass = members[m] as ClassDeclarationSyntax;
            Require(resultClass != null && Signature(resultClass, false) ==
                Signature((ClassDeclarationSyntax)entry.Parts[0].Member, !externalPartials.Contains(entry.Key)), "Class signature changed: " + entry.Key);
            Require(entry.Parts.OrderBy(p => p.Order).SelectMany(p => ((ClassDeclarationSyntax)p.Member).Members).Select(Tokens)
                .SequenceEqual(resultClass.Members.Select(Tokens)), "Member changes detected: " + entry.Key);
        }
    }
    return result;
}

static string RenderEntry(GroupEntry entry, string newline, ISet<string> externalPartials)
{
    var (member, text, _) = entry.Parts[0];
    var start = member.FullSpan.Start;
    var memberText = text[start..member.FullSpan.End];
    static string Trim(string value) => Regex.Replace(value, @"\A(?:[ \t]*\r?\n)+", "").TrimEnd();
    if (entry.Key != null)
    {
        var main = (ClassDeclarationSyntax)member;
        if (entry.Parts.Count > 1)
        {
            var closeLineStart = text.LastIndexOf('\n', main.CloseBraceToken.SpanStart - 1) + 1;
            var closeIndent = Regex.Match(text[closeLineStart..main.CloseBraceToken.SpanStart], @"^[ \t]*").Value;
            var bodies = entry.Parts.OrderBy(p => p.Order).Select(p =>
            {
                var c = (ClassDeclarationSyntax)p.Member;
                return Trim(p.Text[c.OpenBraceToken.Span.End..c.CloseBraceToken.SpanStart]);
            }).Where(b => b.Length > 0);
            memberText = memberText[..(main.OpenBraceToken.Span.End - start)] + newline + string.Join(newline + newline, bodies) +
                newline + closeIndent + memberText[(main.CloseBraceToken.SpanStart - start)..];
        }
        if (!externalPartials.Contains(entry.Key))
        {
            var partial = main.Modifiers.First(t => t.IsKind(SyntaxKind.PartialKeyword));
            memberText = memberText[..(partial.SpanStart - start)] + memberText[(partial.FullSpan.End - start)..];
        }
    }
    return Trim(memberText);
}

sealed record GroupSpec(string Output, string[] Sources, bool StripComments);
sealed record GroupEntry(string? Key, List<(MemberDeclarationSyntax Member, string Text, int Order)> Parts);
