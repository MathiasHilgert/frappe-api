using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>The site of a branch, as an address the public opens.</summary>
internal sealed record Website : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxWebsiteLength;
    public const string InvalidCode = "branches.website.invalid";

    private Website(string value) => Value = value;

    public string Value { get; }

    public static Result<Website> Create(string? value) =>
        ContactText.Website(value) is { } read
            ? new Website(read)
            : Error.Validation(InvalidCode, "It is not the address of a site, such as https://laesquina.com/palermo.");

    public static Website FromStorage(string value) => new(value);
}
