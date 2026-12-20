using System.ComponentModel.DataAnnotations;

namespace Frappe.Geo.Infrastructure.Addresses;

/// <summary>
/// The providers of each country, as configuration may write them: a country is two capital letters, as the
/// catalogue writes it, and a provider is a name in lower-case letters. Anything else would be read as a country
/// with no providers, in silence. A provider is named once in a chain. A name no provider of this release answers to is fine: it is left out.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ProviderChainsAttribute : ValidationAttribute
{
    public ProviderChainsAttribute()
        : base("A country is two capital letters and a provider is a name in lower-case letters, named once.") { }

    public override bool IsValid(object? value) =>
        value is null
        || (
            value is Dictionary<string, string[]> chains
            && chains.All(chain =>
                chain.Key.Length == 2
                && chain.Key.All(char.IsAsciiLetterUpper)
                && chain.Value is not null
                && chain.Value.All(name => name is { Length: > 0 } && name.All(char.IsAsciiLetterLower))
                // A provider named twice would be asked twice by one request when it fails.
                && chain.Value.Distinct(StringComparer.Ordinal).Count() == chain.Value.Length
            )
        );
}
