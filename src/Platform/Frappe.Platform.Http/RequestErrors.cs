namespace Frappe.Platform.Http;

public static class RequestErrors
{
    public const string FieldRequiredCode = "platform.request.field_required";

    public const string UnknownValueCode = "platform.request.unknown_value";

    /// <summary>
    /// The code of a field the framework could not read before any endpoint ran: a value of another type, or a
    /// field the request does not have.
    /// </summary>
    public const string FieldUnreadableCode = "platform.request.field_unreadable";
}
