using System.Text.Json.Serialization;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>What DeepL says of the account.</summary>
internal sealed record DeepLUsage(
    [property: JsonPropertyName("character_count")] long Used,
    [property: JsonPropertyName("character_limit")] long Limit
)
{
    /// <summary>What an account with no limit says it has.</summary>
    private const long NoLimit = 1_000_000_000_000;

    public double? Share => Limit is > 0 and < NoLimit ? (double)Used / Limit : null;
}
