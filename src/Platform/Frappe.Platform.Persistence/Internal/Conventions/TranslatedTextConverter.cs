using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>Stores a <see cref="TranslatedText"/> as JSON, with who wrote each translation and of which original.</summary>
internal sealed class TranslatedTextConverter()
    : ValueConverter<TranslatedText, string>(
        text => StoredTranslatedText.Write(text),
        json => StoredTranslatedText.Read(json)
    );
