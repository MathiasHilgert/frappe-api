using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// <c>FromStorage</c> rebuilds a value that was valid when it was stored. Anywhere but in Infrastructure the value
/// comes from somewhere else, and skipping validation is a hole.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FromStorageAnalyzer : FrappeAnalyzer
{
    private const string Method = "FromStorage";

    /// <summary>The adapters that read storage, and tests.</summary>
    private static readonly ImmutableArray<string> Readers = [".Infrastructure", ".Persistence", "Tests"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.FromStorageOutsideInfrastructure];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var assembly = start.Compilation.AssemblyName ?? string.Empty;
        if (Readers.Any(suffix => assembly.EndsWith(suffix, StringComparison.Ordinal)))
            return;

        start.RegisterOperationAction(
            context =>
            {
                var method = context.Operation switch
                {
                    IInvocationOperation invocation => invocation.TargetMethod,
                    IMethodReferenceOperation reference => reference.Method,
                    _ => null,
                };
                if (
                    method is not { Name: Method, IsStatic: true }
                    || method.ContainingType.Is(context.ContainingSymbol.ContainingType)
                )
                    return;

                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.FromStorageOutsideInfrastructure,
                        context.Operation.Syntax.GetLocation(),
                        method.ContainingType.Name
                    )
                );
            },
            OperationKind.Invocation,
            OperationKind.MethodReference
        );
    }
}
