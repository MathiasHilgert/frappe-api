using System.Text.Json;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Frappe.Translations.Domain.Texts;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Translations.Infrastructure.Persistence.Requests;

/// <summary>The JSON of the texts of a request. It lives as long as the request, a day at most.</summary>
internal sealed record StoredBatch(string Language, IReadOnlyList<StoredBatch.Item> Texts)
{
    private static string Write(TextBatch batch) =>
        JsonSerializer.Serialize(
            new StoredBatch(
                batch.Language.Value,
                [
                    .. batch.Texts.Select(text => new Item(
                        text.Key,
                        text.Text.Value,
                        text.Context.Kind,
                        text.Context.Surrounding
                    )),
                ]
            ),
            JsonSerializerOptions.Web
        );

    private static TextBatch Read(string json)
    {
        var stored = JsonSerializer.Deserialize<StoredBatch>(json, JsonSerializerOptions.Web)!;
        return TextBatch.FromStorage(
            Locale.FromStorage(stored.Language),
            [
                .. stored.Texts.Select(text => new SourceText(
                    text.Key,
                    TranslatableText.FromStorage(text.Text),
                    TextContext.FromStorage(text.Kind, text.Surrounding)
                )),
            ]
        );
    }

    internal sealed record Item(string Key, string Text, string Kind, IReadOnlyList<string> Surrounding);

    [JsonColumn]
    internal sealed class Converter() : ValueConverter<TextBatch, string>(batch => Write(batch), json => Read(json));
}
