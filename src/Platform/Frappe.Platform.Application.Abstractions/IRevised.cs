namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// A versioned response that also says something the version of its aggregate does not tell, and that changes on its
/// own. The <c>ETag</c> then changes with both, and <c>If-Match</c> still judges the version alone: a change of the
/// aggregate is not stale because of what it does not change.
/// </summary>
/// <remarks>Implement it explicitly, so it is no member of the response.</remarks>
public interface IRevised : IVersioned
{
    /// <summary>What the rest of the response says. The same text means that it says the same.</summary>
    string Revision { get; }
}
