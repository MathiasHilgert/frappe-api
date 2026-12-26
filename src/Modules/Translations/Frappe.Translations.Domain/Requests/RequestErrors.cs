using Frappe.Platform.Primitives;

namespace Frappe.Translations.Domain.Requests;

internal static class RequestErrors
{
    public const string AlreadyWaitingCode = "translations.request.already_waiting";

    /// <summary>Two requests of one text arrived together. The one that lost finds the other when it is read again.</summary>
    public static readonly Error AlreadyWaiting = Error.Conflict(
        AlreadyWaitingCode,
        "Another request of the same text was written at the same time."
    );
}
