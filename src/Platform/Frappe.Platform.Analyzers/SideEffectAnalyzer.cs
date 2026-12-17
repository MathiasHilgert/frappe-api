using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A gateway method marked <c>[SideEffect]</c> cannot be rolled back, so it is only called from a type marked
/// <c>[ExternalEffect]</c>, which the platform runs with no ambient unit of work.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SideEffectAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.SideEffectInUnitOfWork];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var sideEffect = start.Compilation.GetTypeByMetadataName(KnownTypes.SideEffect);
        var externalEffect = start.Compilation.GetTypeByMetadataName(KnownTypes.ExternalEffect);
        if (sideEffect is null)
            return;

        start.RegisterOperationAction(
            operationContext =>
            {
                var invocation = (IInvocationOperation)operationContext.Operation;
                var method = invocation.TargetMethod;
                if (!HasSideEffect(method, sideEffect))
                    return;

                for (
                    var type = operationContext.ContainingSymbol.ContainingType;
                    type is not null;
                    type = type.ContainingType
                )
                {
                    if (type.HasAttribute(externalEffect))
                        return;
                }

                operationContext.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.SideEffectInUnitOfWork, invocation.Syntax.GetLocation(), method.Name)
                );
            },
            OperationKind.Invocation
        );
    }

    private static bool HasSideEffect(IMethodSymbol method, INamedTypeSymbol sideEffect)
    {
        if (method.HasAttribute(sideEffect) || method.OriginalDefinition.HasAttribute(sideEffect))
            return true;

        return method
            .ContainingType.AllInterfaces.SelectMany(candidate => candidate.GetMembers().OfType<IMethodSymbol>())
            .Any(member =>
                member.HasAttribute(sideEffect)
                && method.ContainingType.FindImplementationForInterfaceMember(member).Is(method)
            );
    }
}
