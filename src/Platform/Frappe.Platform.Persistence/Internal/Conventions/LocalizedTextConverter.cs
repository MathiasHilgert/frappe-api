using System.Text.Json;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>Stores a <see cref="LocalizedText"/> as a JSON object of locale to text.</summary>
internal sealed class LocalizedTextConverter()
    : ValueConverter<LocalizedText, string>(
        text => JsonSerializer.Serialize(text.Translations, JsonSerializerOptions.Default),
        json =>
            LocalizedText.FromStorage(
                JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default)!
            )
    );
