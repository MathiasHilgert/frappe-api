namespace Frappe.Platform.Persistence.Internal;

/// <summary>The shadow properties the platform adds to entities.</summary>
internal static class ShadowProperties
{
    public const string TenantId = "TenantId";
    public const string CreatedAt = "CreatedAt";
    public const string CreatedBy = "CreatedBy";
    public const string ModifiedAt = "ModifiedAt";
    public const string ModifiedBy = "ModifiedBy";

    /// <summary>The column that holds the ciphertext of a personal value object.</summary>
    public static string Protected(string property) => property + "Protected";

    /// <summary>The column that holds the keyed hash of a personal value object, for exact-match lookups.</summary>
    public static string Lookup(string property) => property + "Lookup";
}
