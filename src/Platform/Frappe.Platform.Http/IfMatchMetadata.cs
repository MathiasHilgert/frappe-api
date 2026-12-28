namespace Frappe.Platform.Http;

/// <summary>Marks an endpoint that takes the caller's expected version from <c>If-Match</c>.</summary>
public sealed class IfMatchMetadata
{
    private IfMatchMetadata(bool isRequired) => IsRequired = isRequired;

    /// <summary>A caller that sends no version changes whichever there is.</summary>
    public static IfMatchMetadata Optional { get; } = new(isRequired: false);

    /// <summary>A caller that sends no version changes nothing.</summary>
    public static IfMatchMetadata Required { get; } = new(isRequired: true);

    public bool IsRequired { get; }
}
