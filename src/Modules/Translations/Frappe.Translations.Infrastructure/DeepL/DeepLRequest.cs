using System.Text.Json.Serialization;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>The body of a call, as DeepL names it.</summary>
internal sealed record DeepLRequest(
    [property: JsonPropertyName("text")] IReadOnlyList<string> Text,
    [property: JsonPropertyName("source_lang")] string SourceLanguage,
    [property: JsonPropertyName("target_lang")] string TargetLanguage,
    [property: JsonPropertyName("context")] string Context
);
