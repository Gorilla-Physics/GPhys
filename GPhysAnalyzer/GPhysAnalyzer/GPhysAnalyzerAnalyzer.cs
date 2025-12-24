using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;

namespace GPhysAnalyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class GPhysAnalyzerAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor DeprecatedRule =
            new DiagnosticDescriptor(
                "ED0001",
                "Extremely deprecated method",
                "Method '{0}' is extremely deprecated and cannot be used",
                "Usage",
                DiagnosticSeverity.Error,
                true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(DeprecatedRule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);

            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        static void AnalyzeInvocation(SyntaxNodeAnalysisContext ctx)
        {
            var invocation = (InvocationExpressionSyntax)ctx.Node;
            var symbol = ctx.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (symbol == null) return;

            if (symbol.GetAttributes().Any(a => a.AttributeClass?.Name == "ExtremelyDeprecatedAttribute"))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(DeprecatedRule, invocation.GetLocation(), symbol.Name));
            }
        }
    }
}