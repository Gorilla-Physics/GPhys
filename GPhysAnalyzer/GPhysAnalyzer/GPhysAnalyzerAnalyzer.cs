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
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using System.Linq;

namespace GPhysAnalyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class GPhysAnalyzerAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor DeprecatedRule =
            new DiagnosticDescriptor(
                "ED0001",
                "Extremely deprecated member",
                "Member '{0}' is extremely deprecated and cannot be used",
                "Usage",
                DiagnosticSeverity.Error,
                true);

        private static readonly DiagnosticDescriptor AsyncVoidRule =
            new DiagnosticDescriptor(
                "ED0002",
                "Async void method",
                "Avoid async void methods. Use async Task instead.",
                "Usage",
                DiagnosticSeverity.Warning,
                true);

        private static readonly DiagnosticDescriptor UnusedParamRule =
            new DiagnosticDescriptor(
                "ED0003",
                "Unused parameter",
                "Parameter '{0}' is never used",
                "Usage",
                DiagnosticSeverity.Warning,
                true);

        private static readonly DiagnosticDescriptor EmptyClassRule =
            new DiagnosticDescriptor(
                "ED0004",
                "Empty class",
                "Class '{0}' is empty and can be removed",
                "Cleanup",
                DiagnosticSeverity.Warning,
                true);

        // makeks it so you cant use [Header("")], since this is a bepinex mod.
        private static readonly DiagnosticDescriptor NoHeaderRule =
            new DiagnosticDescriptor(
                "ED0005",
                "No Header attribute",
                "The [Header] attribute is not allowed in this codebase. Please remove it.",
                "Usage",
                DiagnosticSeverity.Error,
                true);
        // same with SerializeField
        private static readonly DiagnosticDescriptor NoSerializeFieldRule =
            new DiagnosticDescriptor(
                "ED0006",
                "No SerializeField attribute",
                "The [SerializeField] attribute is not allowed in this codebase. Please remove it.",
                "Usage",
                DiagnosticSeverity.Warning,
                true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(DeprecatedRule, AsyncVoidRule, UnusedParamRule, EmptyClassRule, NoHeaderRule, NoSerializeFieldRule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);

            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
            context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression);
            context.RegisterSyntaxNodeAction(AnalyzeMemberAccess, SyntaxKind.SimpleMemberAccessExpression);
            context.RegisterSyntaxNodeAction(AnalyzeIdentifier, SyntaxKind.IdentifierName);

            context.RegisterSymbolAction(AnalyzeMethodSymbol, SymbolKind.Method);

            context.RegisterSymbolAction(AnalyzeParameters, SymbolKind.Method);

            context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);

            context.RegisterSyntaxNodeAction(AnalyzeClassDeclaration, SyntaxKind.ClassDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeAttribute, SyntaxKind.Attribute);
        }

        #region Deprecated Attribute Checks

        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext ctx)
        {
            var invocation = (InvocationExpressionSyntax)ctx.Node;
            var symbol = ctx.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (symbol == null) return;

            if (HasExtremelyDeprecated(symbol))
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, invocation.GetLocation(), symbol.Name));
        }

        private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext ctx)
        {
            var creation = (ObjectCreationExpressionSyntax)ctx.Node;
            var symbol = ctx.SemanticModel.GetSymbolInfo(creation).Symbol as IMethodSymbol;
            if (symbol == null) return;

            if (HasExtremelyDeprecated(symbol) || HasExtremelyDeprecated(symbol.ContainingType))
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, creation.GetLocation(), symbol.ContainingType.Name));
        }

        private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext ctx)
        {
            var memberAccess = (MemberAccessExpressionSyntax)ctx.Node;
            var symbol = ctx.SemanticModel.GetSymbolInfo(memberAccess).Symbol;
            if (symbol == null) return;

            if (HasExtremelyDeprecated(symbol))
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, memberAccess.GetLocation(), symbol.Name));
        }

        private static void AnalyzeIdentifier(SyntaxNodeAnalysisContext ctx)
        {
            var identifier = (IdentifierNameSyntax)ctx.Node;
            var symbol = ctx.SemanticModel.GetSymbolInfo(identifier).Symbol;
            if (symbol == null) return;

            if (HasExtremelyDeprecated(symbol))
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, identifier.GetLocation(), symbol.Name));
        }
        private static void AnalyzeAttribute(SyntaxNodeAnalysisContext ctx)
        {
            var attribute = (AttributeSyntax)ctx.Node;
            var name = attribute.Name.ToString();

            if (name == "Header" || name == "HeaderAttribute" ||
                name.EndsWith(".Header") || name.EndsWith(".HeaderAttribute"))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(NoHeaderRule, attribute.GetLocation()));
            }
            if (name == "SerializeField" || name == "SerializeFieldAttribute" ||
                name.EndsWith(".SerializeField") || name.EndsWith(".SerializeFieldAttribute"))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(NoSerializeFieldRule, attribute.GetLocation()));
            }
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext ctx)
        {
            var type = (INamedTypeSymbol)ctx.Symbol;

            if (type.BaseType != null && HasExtremelyDeprecated(type.BaseType))
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, type.Locations[0], type.BaseType.Name));

            foreach (var iface in type.Interfaces)
            {
                if (HasExtremelyDeprecated(iface))
                    ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, type.Locations[0], iface.Name));
            }
        }

        private static bool HasExtremelyDeprecated(ISymbol symbol)
        {
            return symbol.GetAttributes().Any(a => a.AttributeClass?.Name == "ExtremelyDeprecatedAttribute");
        }

        #endregion Deprecated Attribute Checks

        #region Async Void Check

        private static void AnalyzeMethodSymbol(SymbolAnalysisContext ctx)
        {
            var method = (IMethodSymbol)ctx.Symbol;
            if (method.ReturnsVoid && method.IsAsync)
                ctx.ReportDiagnostic(Diagnostic.Create(AsyncVoidRule, method.Locations[0], method.Name));
        }

        #endregion Async Void Check

        #region Unused Parameter Check

        private static void AnalyzeParameters(SymbolAnalysisContext ctx)
        {
            var method = (IMethodSymbol)ctx.Symbol;

            foreach (var param in method.Parameters)
            {
                bool used = method.DeclaringSyntaxReferences
                    .SelectMany(r => r.GetSyntax().DescendantNodes())
                    .OfType<IdentifierNameSyntax>()
                    .Any(id => id.Identifier.Text == param.Name);

                if (!used)
                    ctx.ReportDiagnostic(Diagnostic.Create(UnusedParamRule, param.Locations[0], param.Name));
            }
        }

        #endregion Unused Parameter Check

        #region Empty Class Check

        private static void AnalyzeClassDeclaration(SyntaxNodeAnalysisContext ctx)
        {
            var classDecl = (ClassDeclarationSyntax)ctx.Node;

            if (classDecl.Members.Count > 0) return;

            if (classDecl.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.AbstractKeyword)))
                return;

            ctx.ReportDiagnostic(Diagnostic.Create(EmptyClassRule, classDecl.Identifier.GetLocation(), classDecl.Identifier.Text));
        }

        #endregion Empty Class Check
    }
}