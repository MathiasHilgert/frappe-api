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
    IReadOnlyDictionary<string, Translation> Translations,
    // Not written when there is none: a text saved before there were any reads the same, and is the same JSON.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? TurnedOff = null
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

        string[] turnedOff = [.. text.TurnedOff.Select(language => language.Value).Order(StringComparer.Ordinal)];
        return JsonSerializer.Serialize(
            new StoredTranslatedText(
                text.Language.Value,
                text.Original.Value,
                text.Mode,
                translations,
                turnedOff.Length == 0 ? null : turnedOff
            ),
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
            stored.Translations.ToDictionary(pair => Locale.FromStorage(pair.Key), pair => pair.Value),
            stored.TurnedOff?.Select(Locale.FromStorage)
        );
    }
}
