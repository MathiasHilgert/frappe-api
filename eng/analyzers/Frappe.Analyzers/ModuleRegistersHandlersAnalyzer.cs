using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Analyzers;

/// <summary>
/// FRP007 (CQRS-12): in a <c>Frappe.&lt;M&gt;.Infrastructure</c> assembly, <c>&lt;M&gt;Module.Add&lt;M&gt;</c> calls, directly in its
/// body, the <c>Frappe.&lt;M&gt;.Application.&lt;M&gt;Handlers.Add&lt;M&gt;Handlers</c> the generator writes.
/// </summary>
/// <remarks>
/// Skipped when no such method is visible to the compilation. A call made only from a helper method, a lambda or a local function does
/// not count. Test code (the build property FrappeTestCode) is exempt.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModuleRegistersHandlersAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FRP007",
        "CQRS-12: Add<M> calls Add<M>Handlers directly",
        "CQRS-12: {0}.{1} does not call {2} directly in its body",
        "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A module that does not register its handlers fails only on the first request that needs one; Add<M> calls the " +
                     "generated Add<M>Handlers directly so the build sees it (CQRS-12).");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var module = FrappeBuild.InfrastructureModuleOf(start.Compilation.AssemblyName);
            if (module is null || FrappeBuild.IsTestCode(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                return;
            }

            var registration = start.Compilation
                .GetTypeByMetadataName($"Frappe.{module}.Application.{module}Handlers")?
                .GetMembers($"Add{module}Handlers")
                .OfType<IMethodSymbol>()
                .FirstOrDefault(method => start.Compilation.IsSymbolAccessibleWithin(method, start.Compilation.Assembly));
            if (registration is null)
            {
                return;
            }

            start.RegisterOperationBlockAction(block => AnalyzeBlock(block, module, registration));
        });
    }

    private static void AnalyzeBlock(OperationBlockAnalysisContext context, string module, IMethodSymbol registration)
    {
        if (context.OwningSymbol is not IMethodSymbol { Name: var name, ContainingType: { } container } method)
        {
            return;
        }

        // A method written in a C# 14 extension block belongs to the static class that encloses the block.
        var type = (container.IsExtension ? container.ContainingType : container)?.Name;
        if (name != "Add" + module || type != module + "Module")
        {
            return;
        }

        var calls = context.OperationBlocks
            .SelectMany(block => block.DescendantsAndSelf())
            .OfType<IInvocationOperation>()
            .Any(call => IsRegistration(call, registration) && IsDirect(call));
        if (!calls)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule, method.Locations[0], type, name, $"{registration.ContainingType.Name}.{registration.Name}"));
        }
    }

    private static bool IsRegistration(IInvocationOperation call, IMethodSymbol registration) =>
        SymbolEqualityComparer.Default.Equals((call.TargetMethod.ReducedFrom ?? call.TargetMethod).OriginalDefinition, registration);

    private static bool IsDirect(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return false;
            }
        }

        return true;
    }
}
