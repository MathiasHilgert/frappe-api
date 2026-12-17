using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A query service only reads, so every query over a <c>DbSet</c> starts with <c>AsNoTracking()</c>: a tracked read
/// costs a snapshot per row, and could be saved by whoever shares the unit of work.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TrackingQueryAnalyzer : FrappeAnalyzer
{
    private const string Suffix = "QueryService";
    private const string NoTracking = "AsNoTracking";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.TrackingQueryService];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var set = start.Compilation.GetTypeByMetadataName(KnownTypes.DbSet);
        if (set is null)
            return;

        start.RegisterOperationAction(
            context =>
            {
                var source = context.Operation;
                if (
                    !(source.Type?.OriginalDefinition).Is(set)
                    || !context.ContainingSymbol.ContainingType.AllInterfaces.Any(contract =>
                        contract.Name.EndsWith(Suffix, StringComparison.Ordinal)
                    )
                )
                    return;

                var user = source.Parent;
                while (user is IConversionOperation or IArgumentOperation)
                    user = user.Parent;

                if (user is IInvocationOperation { TargetMethod.Name: NoTracking })
                    return;

                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.TrackingQueryService,
                        source.Syntax.GetLocation(),
                        ((INamedTypeSymbol)source.Type!).TypeArguments[0].Name
                    )
                );
            },
            OperationKind.PropertyReference,
            OperationKind.FieldReference,
            OperationKind.Invocation
        );
    }
}
