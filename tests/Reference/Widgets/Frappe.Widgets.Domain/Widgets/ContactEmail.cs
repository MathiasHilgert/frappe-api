using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Widgets;

/// <summary>The e-mail address of the person to contact about a widget. Personal data: stored encrypted.</summary>
[Personal]
internal sealed record ContactEmail : IValueObject<string>
{
    public const int MaxLength = 254;
    public const string InvalidCode = "widgets.contact_email.invalid";

    private ContactEmail(string value) => Value = value;

    public string Value { get; }

    public static Result<ContactEmail> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        return at > 0 && at < trimmed.Length - 1 && trimmed.Length <= MaxLength
            ? new ContactEmail(trimmed)
            : Error.Validation(InvalidCode, "The contact e-mail address is not valid.");
    }

    public static ContactEmail FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
