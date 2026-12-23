using Frappe.Audit.Domain.Entries;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries;

internal static class EntryErrors
{
    public const string NotFoundCode = "audit.entry.not_found";

    public const string AccessNotAllowedCode = "audit.entry.access_not_allowed";

    /// <summary>
    /// An empty list would say that nobody was refused, which is not what happens: whoever asks is not to be told.
    /// </summary>
    public static readonly Error AccessNotAllowed = Error.Forbidden(
        AccessNotAllowedCode,
        $"Delicate reads, sessions and refusals need the permission {EntryPermissions.ViewAccess}."
    );

    public static Error NotFound(EntryId id) => Error.NotFound(NotFoundCode, $"The audit has no entry {id.Value}.");
}
