using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Platform.Triggers;

namespace Frappe.Businesses.Presentation.Support;

/// <summary>What a command shows is a line of JSON, for <c>jq</c> or to be kept.</summary>
internal static class SupportLines
{
    private static readonly JsonSerializerOptions Lines = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // It goes to a terminal and never to a page, so a letter is written as a letter.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void Write<T>(IOperatorOutput output, T shown) =>
        output.WriteLine(JsonSerializer.Serialize(shown, Lines));
}
