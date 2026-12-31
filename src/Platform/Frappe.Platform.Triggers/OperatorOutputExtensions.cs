using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Frappe.Platform.Triggers;

/// <summary>What a command shows is a line of JSON, for <c>jq</c> or to be kept.</summary>
public static class OperatorOutputExtensions
{
    private static readonly JsonSerializerOptions Lines = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // It goes to a terminal and never to a page, so a letter is written as a letter.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes it as one line, with its states as the API writes them and without what it does not have.</summary>
    public static void WriteJson<T>(this IOperatorOutput output, T shown)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.WriteLine(JsonSerializer.Serialize(shown, Lines));
    }
}
