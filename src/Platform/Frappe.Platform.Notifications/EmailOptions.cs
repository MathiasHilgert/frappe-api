using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Notifications;

/// <summary>How the Worker sends email.</summary>
public sealed class EmailOptions : IValidatableObject
{
    public const string Section = "Notifications:Email";

    /// <summary>The provider. It has no default: one that delivers nothing is chosen on purpose.</summary>
    [Required]
    public EmailProvider? Provider { get; set; }

    /// <summary>The address every email comes from; in production, of a domain the provider has verified.</summary>
    [Required]
    [EmailAddress]
    public string From { get; set; } = string.Empty;

    /// <summary>The name shown next to the address.</summary>
    public string? FromName { get; set; }

    /// <summary>The address of the provider's API, ending in a slash. Only Mailpit needs one.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>The credential of the provider. Only Resend needs one.</summary>
    public string? ApiToken { get; set; }

    internal Uri BaseAddress => Endpoint ?? new Uri("https://api.resend.com/");

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Provider == EmailProvider.Mailpit && Endpoint is null)
            yield return new($"{nameof(Endpoint)} is required for {Provider}.", [nameof(Endpoint)]);

        if (Provider == EmailProvider.Resend && string.IsNullOrWhiteSpace(ApiToken))
            yield return new($"{nameof(ApiToken)} is required for {Provider}.", [nameof(ApiToken)]);
    }
}
