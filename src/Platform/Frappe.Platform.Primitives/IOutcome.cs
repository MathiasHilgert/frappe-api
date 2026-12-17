using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Primitives;

/// <summary>What <see cref="Result"/> and <see cref="Result{T}"/> have in common: success, or an expected failure.</summary>
public interface IOutcome
{
    bool IsSuccess { get; }

    bool IsFailure { get; }

    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Error is the name the authoring model uses; the rule only protects Visual Basic callers, which this repository never has."
    )]
    Error Error { get; }
}
