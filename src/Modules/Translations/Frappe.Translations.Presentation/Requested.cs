using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Presentation;

/// <summary>What another module asks for, checked.</summary>
internal static class Requested
{
    public static Result<TextBatch> Batch(string language, IReadOnlyList<TextToTranslate> texts, BatchLimits limits)
    {
        var from = Locale.Create(language);
        if (from.IsFailure)
            return from.Error;

        List<SourceText> read = new(texts.Count);
        foreach (var asked in texts)
        {
            var text = TranslatableText.Create(asked.Text);
            if (text.IsFailure)
                return text.Error;

            var context = TextContext.Create(asked.Kind, asked.Surrounding);
            if (context.IsFailure)
                return context.Error;

            read.Add(new(asked.Key, text.Value, context.Value));
        }

        return TextBatch.Create(from.Value, read, limits);
    }

    /// <summary>
    /// What to queue. A request for no language only withdraws another, so nothing of its texts is read nor kept.
    /// </summary>
    public static Result<TextBatch> Batch(
        string language,
        IReadOnlyList<Locale>? to,
        IReadOnlyList<TextToTranslate> texts,
        BatchLimits limits
    )
    {
        if (to is not [])
            return Batch(language, texts, limits);

        var from = Locale.Create(language);
        return from.IsSuccess ? TextBatch.None(from.Value) : from.Error;
    }

    /// <summary>The languages named; none when nobody named any.</summary>
    public static Result<IReadOnlyList<Locale>?> Languages(IReadOnlyList<string>? tags)
    {
        if (tags is null)
            return Result.Of<IReadOnlyList<Locale>?>(null);

        List<Locale> read = new(tags.Count);
        foreach (var tag in tags)
        {
            var language = Locale.Create(tag);
            if (language.IsFailure)
                return language.Error;

            read.Add(language.Value);
        }

        return Result.Of<IReadOnlyList<Locale>?>(read);
    }
}
