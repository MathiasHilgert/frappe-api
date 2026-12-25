using System.Text.Json.Serialization;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>What DeepL answers. It never leaves this adapter.</summary>
internal sealed record DeepLAnswer(
    [property: JsonPropertyName("translations")] IReadOnlyList<DeepLAnswer.Item>? Translations
)
{
    internal sealed record Item([property: JsonPropertyName("text")] string? Text);
}
