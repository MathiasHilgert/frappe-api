namespace Frappe.Businesses.Application.Businesses;

/// <summary>The copy of the language of a business that every request without one reads.</summary>
internal static class BusinessLanguage
{
    /// <summary>What it is cached as. Whoever changes the language drops the copy.</summary>
    public const string Name = "businesses.language";
}
