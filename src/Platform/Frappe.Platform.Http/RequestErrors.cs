namespace Frappe.Platform.Http;

public static class RequestErrors
{
    public const string FieldRequiredCode = "platform.request.field_required";

    public const string UnknownValueCode = "platform.request.unknown_value";

    /// <summary>
    /// The code of a field the framework could not read before any endpoint ran: a value of another type, a
    /// field the request does not have, or one that is sent twice.
    /// </summary>
    public const string FieldUnreadableCode = "platform.request.field_unreadable";
}
