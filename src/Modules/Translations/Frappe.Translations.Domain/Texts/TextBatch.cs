using System.Text;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Translations.Domain.Texts;

/// <summary>The texts of one request, all in one language.</summary>
internal sealed record TextBatch
{
    public const string EmptyCode = "translations.text_batch.empty";
    public const string TooLargeCode = "translations.text_batch.too_large";
    public const string KeysRepeatedCode = "translations.text_batch.keys_repeated";

    private TextBatch(Locale language, IReadOnlyList<SourceText> texts)
    {
        Language = language;
        Texts = texts;
    }

    /// <summary>The language they are written in.</summary>
    public Locale Language { get; }

    public IReadOnlyList<SourceText> Texts { get; }

    public static Result<TextBatch> Create(Locale language, IReadOnlyList<SourceText> texts, BatchLimits limits)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(limits);
        if (texts.Count == 0)
            return Error.Validation(EmptyCode, "There is no text to translate.");

        if (texts.Count > limits.Texts || texts.Sum(BytesOf) > limits.Bytes)
            return Error.Validation(
                TooLargeCode,
                $"Up to {limits.Texts} texts are translated at once, of up to {limits.Bytes} bytes in all."
            );

        return texts.Select(text => text.Key).Distinct(StringComparer.Ordinal).Count() == texts.Count
            ? new TextBatch(language, texts)
            : Error.Validation(KeysRepeatedCode, "Each text of a request has a key of its own.");
    }

    /// <summary>The one of a request that only withdraws another: it says nothing of what is withdrawn.</summary>
    public static TextBatch None(Locale language) => new(language, []);

    public static TextBatch FromStorage(Locale language, IReadOnlyList<SourceText> texts) => new(language, texts);

    private static int BytesOf(SourceText text) =>
        Encoding.UTF8.GetByteCount(text.Key)
        + Encoding.UTF8.GetByteCount(text.Text.Value)
        + Encoding.UTF8.GetByteCount(text.Context.Kind)
        + text.Context.Surrounding.Sum(Encoding.UTF8.GetByteCount);
}
