namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// The key of the current request, for a use case that keeps the keys itself: one that creates a tenant, since the
/// platform keeps them inside of one. Every other use case ignores that its request has a key.
/// </summary>
public interface ICurrentRequestKey
{
    /// <summary>The key. Asking for it in a run whose endpoint requires none is a mistake of the code, and throws.</summary>
    RequestKey Key { get; }
}
