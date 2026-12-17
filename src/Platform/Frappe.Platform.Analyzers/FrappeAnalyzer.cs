using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>The shared setup of every in-house analyzer: concurrent, generated code ignored.</summary>
public abstract class FrappeAnalyzer : DiagnosticAnalyzer
{
    public sealed override void Initialize(AnalysisContext context)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Register);
    }

    protected abstract void Register(CompilationStartAnalysisContext start);
}
