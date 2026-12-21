namespace Frappe.Identity.Domain.Legal;

/// <summary>What the platform asks people to accept. Each one changes on its own and has versions of its own.</summary>
internal enum LegalDocumentKind
{
    Terms = 0,
    Privacy = 1,
}
