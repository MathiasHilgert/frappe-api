using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Dependencies;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>How DeepL is reached. The key is a secret, set by environment.</summary>
internal sealed class DeepLOptions : GatewayOptions, IValidatableObject
{
    public const string Section = "Translations:DeepL";

    /// <summary>What the key of a free account ends in: it is served at an address of its own.</summary>
    private const string FreeKeyEnd = ":fx";

    private static readonly Uri Free = new("https://api-free.deepl.com/");

    private static readonly Uri Paid = new("https://api.deepl.com/");

    /// <summary>
    /// The key. With none nothing is translated, and everything else works. It travels in a header, so it holds no space
    /// and no line break: a secret read from a file often ends in one.
    /// </summary>
    [RegularExpression(@"^[\x21-\x7E]*$", ErrorMessage = "The key has a space, a line break or a letter no key has.")]
    public string? ApiKey { get; set; }

    /// <summary>How long one call waits.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:01:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The most calls in <see cref="CallsWindow"/>, of every process together. On 2026-12-25 a free account took some 55 at
    /// once and then refused all for up to half a minute, and took 68 a minute for as long as they came one by one.
    /// </summary>
    [Range(1, 100_000)]
    public int Calls { get; set; } = 35;

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan CallsWindow { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The address goes with the key, so nobody has to write it.</summary>
    public void CompleteAddress() =>
        BaseAddress ??= ApiKey?.EndsWith(FreeKeyEnd, StringComparison.Ordinal) == true ? Free : Paid;

    /// <summary>The key travels there, so configuration may not send it in the clear.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (
            BaseAddress is { } address
            && !(address.IsAbsoluteUri && string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        )
            yield return new("The address must start with https://.", [nameof(BaseAddress)]);
    }
}
