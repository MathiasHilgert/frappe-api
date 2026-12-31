namespace Frappe.Identity.Domain.Legal;

/// <summary>
/// What the platform asks people to accept. Each one changes on its own and has versions of its own. Each has a bit of its own too, so
/// two that are written at once are none of them.
/// </summary>
internal enum LegalDocumentKind
{
    Terms = 1,
    Privacy = 2,
}
