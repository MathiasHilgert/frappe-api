using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// The code a subscriber declares as already handled or retryable is a reference to an error code constant, so
/// it exists: a literal can name a code that no error carries, and the override would silently never apply.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ErrorCodeReferenceAnalyzer : FrappeAnalyzer
{
    private const string CodeSuffix = "Code";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.UnknownErrorCode];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var alreadyHandled = start.Compilation.GetTypeByMetadataName(KnownTypes.AlreadyHandled);
        var retryOn = start.Compilation.GetTypeByMetadataName(KnownTypes.RetryOn);
        if (alreadyHandled is null && retryOn is null)
            return;

        start.RegisterSyntaxNodeAction(
            nodeContext =>
            {
                var attribute = (AttributeSyntax)nodeContext.Node;
                var type = nodeContext
                    .SemanticModel.GetSymbolInfo(attribute, nodeContext.CancellationToken)
                    .Symbol?.ContainingType;
                if (
                    !SymbolEqualityComparer.Default.Equals(type, alreadyHandled)
                    && !SymbolEqualityComparer.Default.Equals(type, retryOn)
                )
                    return;

                if (attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is not { } argument)
                    return;

                var referenced = nodeContext
                    .SemanticModel.GetSymbolInfo(argument, nodeContext.CancellationToken)
                    .Symbol;
                if (
                    referenced is IFieldSymbol { IsConst: true } constant
                    && constant.Name.EndsWith(CodeSuffix, StringComparison.Ordinal)
                )
                    return;

                nodeContext.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.UnknownErrorCode, argument.GetLocation(), type!.Name)
                );
            },
            SyntaxKind.Attribute
        );
    }
}
