using Frappe.Platform.Persistence.Internal;

namespace Frappe.Platform.Persistence;

/// <summary>The names of the shadow properties behind a personal value object, for use with <c>EF.Property</c>.</summary>
public static class PersonalColumns
{
    /// <summary>The keyed hash of the property, present when the entity was configured with <c>HasPersonalLookup</c>.</summary>
    public static string Lookup(string property) => ShadowProperties.Lookup(property);
}
