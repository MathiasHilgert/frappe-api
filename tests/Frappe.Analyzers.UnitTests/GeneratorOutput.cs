using Microsoft.CodeAnalysis;

namespace Frappe.Analyzers.UnitTests;

/// <summary>What one generator run added.</summary>
/// <param name="Sources">The text of every source it generated.</param>
/// <param name="Diagnostics">What the generator itself reported.</param>
/// <param name="Errors">The errors of the compilation with the generated sources added.</param>
/// <param name="RerunReasons">
/// Why each output was produced again when the generator ran a second time after an unrelated file was added: Cached or Unchanged
/// when the pipeline caches.
/// </param>
internal sealed record GeneratorOutput(
    IReadOnlyList<string> Sources,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<Diagnostic> Errors,
    IReadOnlyList<IncrementalStepRunReason> RerunReasons);
