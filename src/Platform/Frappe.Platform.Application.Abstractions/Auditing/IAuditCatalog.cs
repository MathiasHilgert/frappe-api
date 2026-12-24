using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What the loaded modules say about what the audit calls by a code. An old entry may name something no module has any
/// more: a text that is not there is the code itself, and values nobody answers for are shown to nobody.
/// </summary>
public interface IAuditCatalog
{
    /// <summary>What was done, as a person says it.</summary>
    string TextOfAction(string action, Locale locale);

    /// <summary>A kind of thing, as a person says it.</summary>
    /// <param name="type">What the audit calls a kind of thing: <c>widgets.widget</c>.</param>
    /// <param name="locale">The language.</param>
    string TextOfTarget(string type, Locale locale);

    /// <summary>A field of a kind of thing, as a person says it.</summary>
    string TextOfField(string type, string field, Locale locale);

    /// <summary>The permission that shows the values of a kind of thing; <see langword="null"/> when nobody in a tenant sees them.</summary>
    string? PermissionFor(string type);
}
