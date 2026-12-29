using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of X, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed record XUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxXLength;
    public const string InvalidCode = "businesses.x_user.invalid";

    private XUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://x.com/{Value}";

    public static Result<XUser> Create(string? value) =>
        ContactText.X(value) is { } read
            ? new XUser(read)
            : Error.Validation(InvalidCode, "It is not a user of X, such as laesquina.");

    public static XUser FromStorage(string value) => new(value);
}
