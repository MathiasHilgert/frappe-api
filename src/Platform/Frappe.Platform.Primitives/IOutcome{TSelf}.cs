using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Primitives;

/// <summary>A result type the platform can build from an error, for example when a commit fails.</summary>
/// <typeparam name="TSelf">The result type itself.</typeparam>
public interface IOutcome<TSelf> : IOutcome
    where TSelf : IOutcome<TSelf>
{
    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Error is the name the authoring model uses; the rule only protects Visual Basic callers, which this repository never has."
    )]
    static abstract TSelf Failure(Error error);
}
