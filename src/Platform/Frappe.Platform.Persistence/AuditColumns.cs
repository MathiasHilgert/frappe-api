using Frappe.Platform.Persistence.Internal;

namespace Frappe.Platform.Persistence;

/// <summary>The names of the shadow properties that audit an aggregate, for use with <c>EF.Property</c>.</summary>
public static class AuditColumns
{
    public const string CreatedAt = ShadowProperties.CreatedAt;
    public const string ModifiedAt = ShadowProperties.ModifiedAt;
}
