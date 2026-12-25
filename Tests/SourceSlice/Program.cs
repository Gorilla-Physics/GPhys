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

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args.Length == 2 && args[0] == "--list")
{
    foreach (var (ns, member) in TopLevel(Load(args[1])))
        Console.WriteLine(ns + "." + Name(member));
    return 0;
}
if (args.Length != 4 || args[2] is not ("--keep" or "--drop"))
{
    Console.Error.WriteLine("Usage: SourceSlice <input.cs> <outputFolder> --keep|--drop <Type,Type,...>");
    Console.Error.WriteLine("       SourceSlice --list <input.cs>");
    return 2;
}

var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
var keepMode = args[2] == "--keep";
var names = args[3].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
var root = Load(input);
var types = TopLevel(root).ToList();
var unknown = names.Except(types.Select(t => Name(t.Member))).ToArray();
if (unknown.Length > 0)
    throw new InvalidOperationException($"{Path.GetFileName(input)} has no top-level type named {string.Join(", ", unknown)}.");

var text = root.SyntaxTree.GetText().ToString();
var newline = text.Contains("\r\n") ? "\r\n" : "\n";
var imports = string.Join(newline, root.Usings.Select(u => u.WithoutTrivia().ToFullString()));
Directory.CreateDirectory(output);
var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var (ns, member) in types.Where(t => names.Contains(Name(t.Member)) == keepMode))
{
    var file = Name(member) + ".cs";
    if (!written.Add(file) || File.Exists(Path.Combine(output, file)))
    {
        file = ns + "." + Name(member) + ".cs";
        written.Add(file);
    }
    var body = member.WithoutLeadingTrivia().ToFullString().TrimEnd();
    File.WriteAllText(Path.Combine(output, file),
        imports + newline + newline + "namespace " + ns + newline + "{" + newline + "    " + body + newline + "}" + newline);
    Console.WriteLine("Sliced " + ns + "." + Name(member) + " -> " + file);
}

var namespaces = root.Usings.Where(u => u.Alias == null && u.StaticKeyword.IsKind(SyntaxKind.None))
    .Select(u => u.NamespaceOrType.ToString()).Distinct().Select(n => "namespace " + n + " { }");
File.WriteAllText(Path.Combine(output, Path.GetFileNameWithoutExtension(input) + ".Namespaces.cs"), string.Join(newline, namespaces) + newline);
return 0;

static CompilationUnitSyntax Load(string path)
{
    var root = CSharpSyntaxTree.ParseText(File.ReadAllText(path), new CSharpParseOptions(LanguageVersion.Preview)).GetCompilationUnitRoot();
    if (root.ContainsDiagnostics)
        throw new InvalidOperationException("Syntax errors in " + path);
    if (root.Members.Any(m => m is not NamespaceDeclarationSyntax))
        throw new InvalidOperationException(path + " must only contain block namespaces.");
    return root;
}

static IEnumerable<(string Namespace, MemberDeclarationSyntax Member)> TopLevel(CompilationUnitSyntax root) =>
    root.Members.Cast<NamespaceDeclarationSyntax>().SelectMany(n => n.Members.Select(m => (n.Name.ToString(), m)));

static string Name(MemberDeclarationSyntax member) => member switch
{
    BaseTypeDeclarationSyntax type => type.Identifier.Text,
    DelegateDeclarationSyntax del => del.Identifier.Text,
    _ => throw new InvalidOperationException("Unsupported namespace member: " + member.Kind())
};
