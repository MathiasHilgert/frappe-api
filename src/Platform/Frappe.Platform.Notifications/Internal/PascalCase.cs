using System.Text.Json;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>Mailpit's API names its members <c>Subject</c>, not <c>subject</c>.</summary>
internal static class PascalCase
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = null };
}
