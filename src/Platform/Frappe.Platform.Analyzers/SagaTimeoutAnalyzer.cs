using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A saga that waits for an answer that never comes stays open forever and nobody notices. So the step that starts
/// it, and any step that sends a command, also requests a timeout or completes the saga, and every timeout it
/// requests has a method that handles it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SagaTimeoutAnalyzer : FrappeAnalyzer
{
    private const string Send = "Send";
    private const string RequestTimeout = "RequestTimeout";
    private const string Complete = "Complete";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.SagaWaitsForever, Descriptors.UnhandledTimeout];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        if (
            start.Compilation.GetTypeByMetadataName(KnownTypes.Saga) is not { } saga
            || start.Compilation.GetTypeByMetadataName(KnownTypes.SagaContext) is not { } context
            || start.Compilation.GetTypeByMetadataName(KnownTypes.StartedBy) is not { } startedBy
            || start.Compilation.GetTypeByMetadataName(KnownTypes.Handles) is not { } handles
            || start.Compilation.GetTypeByMetadataName(KnownTypes.HandlesTimeout) is not { } handlesTimeout
        )
            return;

        start.RegisterSymbolStartAction(
            symbolStart =>
            {
                var type = (INamedTypeSymbol)symbolStart.Symbol;
                if (!IsSaga(type, saga))
                    return;

                ConcurrentBag<(ISymbol Caller, IMethodSymbol Target, Location Location)> calls = [];
                symbolStart.RegisterOperationAction(
                    operation =>
                    {
                        var target = ((IInvocationOperation)operation.Operation).TargetMethod;
                        calls.Add((operation.ContainingSymbol, target, operation.Operation.Syntax.GetLocation()));
                    },
                    OperationKind.Invocation
                );
                symbolStart.RegisterSymbolEndAction(end =>
                {
                    var made = calls.ToList();
                    ReportEndlessWaits(end, type, made, context, [handles, handlesTimeout], startedBy);
                    ReportUnhandledTimeouts(end, type, made, context, handlesTimeout);
                });
            },
            SymbolKind.NamedType
        );
    }

    private static bool IsSaga(INamedTypeSymbol type, INamedTypeSymbol saga)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.Is(saga))
                return !type.IsAbstract;
        }

        return false;
    }

    private static void ReportEndlessWaits(
        SymbolAnalysisContext end,
        INamedTypeSymbol type,
        List<(ISymbol Caller, IMethodSymbol Target, Location Location)> calls,
        INamedTypeSymbol context,
        INamedTypeSymbol[] contracts,
        INamedTypeSymbol startedBy
    )
    {
        foreach (
            var contract in type.AllInterfaces.Where(candidate =>
                contracts.Any(known => candidate.OriginalDefinition.Is(known))
            )
        )
        {
            var member = contract.GetMembers().OfType<IMethodSymbol>().Single();
            if (type.FindImplementationForInterfaceMember(member) is not IMethodSymbol step)
                continue;

            var message = contract.TypeArguments[0];
            var starts = type.AllInterfaces.Any(candidate =>
                candidate.OriginalDefinition.Is(startedBy) && candidate.TypeArguments[0].Is(message)
            );
            var reached = Reached(step, calls, context);
            if ((starts || reached.Contains(Send)) && !reached.Contains(RequestTimeout) && !reached.Contains(Complete))
                end.ReportDiagnostic(Diagnostic.Create(Descriptors.SagaWaitsForever, step.Locations[0], message.Name));
        }
    }

    private static void ReportUnhandledTimeouts(
        SymbolAnalysisContext end,
        INamedTypeSymbol type,
        List<(ISymbol Caller, IMethodSymbol Target, Location Location)> calls,
        INamedTypeSymbol context,
        INamedTypeSymbol handlesTimeout
    )
    {
        foreach (var (_, target, location) in calls)
        {
            if (
                !string.Equals(target.Name, RequestTimeout, StringComparison.Ordinal)
                || !target.ContainingType.Is(context)
            )
                continue;

            var timeout = target.TypeArguments[0];
            var handled = type.AllInterfaces.Any(candidate =>
                candidate.OriginalDefinition.Is(handlesTimeout) && candidate.TypeArguments[0].Is(timeout)
            );
            if (!handled)
                end.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.UnhandledTimeout, location, type.Name, timeout.Name)
                );
        }
    }

    /// <summary>The names of the context methods a step calls, directly or through the saga's own methods.</summary>
    private static HashSet<string> Reached(
        IMethodSymbol step,
        List<(ISymbol Caller, IMethodSymbol Target, Location Location)> calls,
        INamedTypeSymbol context
    )
    {
        HashSet<string> reached = new(StringComparer.Ordinal);
        HashSet<ISymbol> seen = new(SymbolEqualityComparer.Default);
        Stack<ISymbol> pending = new([step]);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!seen.Add(current))
                continue;

            foreach (var call in calls.Where(call => call.Caller.Is(current)))
            {
                if (call.Target.ContainingType.Is(context))
                    reached.Add(call.Target.Name);
                else
                    pending.Push(call.Target);
            }
        }

        return reached;
    }
}
