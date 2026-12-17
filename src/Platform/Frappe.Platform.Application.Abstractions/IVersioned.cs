namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// A response that describes one aggregate carries the aggregate's version. The HTTP surface sends it as the
/// <c>ETag</c>, and takes it back in <c>If-Match</c> as the version the caller expects to change.
/// </summary>
public interface IVersioned
{
    long Version { get; }
}
