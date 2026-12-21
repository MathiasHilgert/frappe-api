using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Http;

namespace Frappe.Identity.Presentation.Registrations.Register;

/// <summary>The version of each document that a person accepts.</summary>
internal sealed record AcceptedVersions(
    [property: MapsTo<DocumentVersion>] string Terms,
    [property: MapsTo<DocumentVersion>] string Privacy
);
