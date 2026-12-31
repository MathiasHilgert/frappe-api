using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// The audit writes who asked for a delicate read by itself, and only its handler knows what it showed. One that
/// forgets to say it leaves an entry that is about nothing, and nobody notices until somebody looks for who saw a
/// thing.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DelicateReadAnalyzer : FrappeAnalyzer
{
    private const string About = "About";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.DelicateReadOfNothing];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var handler = start.Compilation.GetTypeByMetadataName(KnownTypes.QueryHandler);
        var audited = start.Compilation.GetTypeByMetadataName(KnownTypes.Audited);
        var note = start.Compilation.GetTypeByMetadataName(KnownTypes.AuditNote);
        if (handler is null || audited is null || note is null)
            return;

        start.RegisterSymbolStartAction(
            symbol =>
            {
                var type = (INamedTypeSymbol)symbol.Symbol;
                var query = type
                    .AllInterfaces.Where(contract => contract.OriginalDefinition.Is(handler))
                    .Select(contract => contract.TypeArguments[0])
                    .FirstOrDefault(message => message.HasAttribute(audited));
                if (type.TypeKind != TypeKind.Class || query is null)
                    return;

                var isSaid = 0;
                symbol.RegisterOperationAction(
                    context =>
                    {
                        var called = ((IInvocationOperation)context.Operation).TargetMethod;
                        if (
                            string.Equals(called.Name, About, StringComparison.Ordinal)
                            && called.ContainingType.Is(note)
                        )
                            Interlocked.Exchange(ref isSaid, 1);
                    },
                    OperationKind.Invocation
                );
                symbol.RegisterSymbolEndAction(context =>
                {
                    if (isSaid == 0)
                    {
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                Descriptors.DelicateReadOfNothing,
                                type.Locations[0],
                                type.Name,
                                query.Name
                            )
                        );
                    }
                });
            },
            SymbolKind.NamedType
        );
    }
}
