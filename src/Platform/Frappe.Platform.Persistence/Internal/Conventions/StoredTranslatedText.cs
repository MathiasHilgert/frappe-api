using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>
/// The JSON of a <see cref="TranslatedText"/>. Its names are in the tables of every module that keeps one, so none
/// changes. The languages are in order: the same text is always the same JSON.
/// </summary>
internal sealed record StoredTranslatedText(
    string Language,
    string Original,
    TranslationMode Mode,
    IReadOnlyDictionary<string, Translation> Translations
)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
    };

    public static string Write(TranslatedText text)
    {
        var translations = new SortedDictionary<string, Translation>(StringComparer.Ordinal);
        foreach (var (language, translation) in text.Translations)
            translations.Add(language.Value, translation);

        return JsonSerializer.Serialize(
            new StoredTranslatedText(text.Language.Value, text.Original.Value, text.Mode, translations),
            Json
        );
    }

    public static TranslatedText Read(string json)
    {
        var stored = JsonSerializer.Deserialize<StoredTranslatedText>(json, Json)!;
        return TranslatedText.FromStorage(
            Locale.FromStorage(stored.Language),
            TranslatableText.FromStorage(stored.Original),
            stored.Mode,
            stored.Translations.ToDictionary(pair => Locale.FromStorage(pair.Key), pair => pair.Value)
        );
    }
}
