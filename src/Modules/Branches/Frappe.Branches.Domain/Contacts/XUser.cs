using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>A user of X, without the <c>@</c>.</summary>
internal sealed record XUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxXLength;
    public const string InvalidCode = "branches.x_user.invalid";

    private XUser(string value) => Value = value;

    public string Value { get; }

    public static Result<XUser> Create(string? value) =>
        ContactText.X(value) is { } read
            ? new XUser(read)
            : Error.Validation(InvalidCode, "It is not a user of X, such as laesquina_1.");

    public static XUser FromStorage(string value) => new(value);
}
