namespace Frappe.Platform.Http;

/// <summary>Marks an endpoint that takes the caller's expected version from <c>If-Match</c>.</summary>
public sealed class IfMatchMetadata
{
    private IfMatchMetadata() { }

    public static IfMatchMetadata Instance { get; } = new();
}
