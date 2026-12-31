using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>A page or a user of Facebook, without the <c>@</c>.</summary>
internal sealed record FacebookUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxFacebookLength;
    public const string InvalidCode = "branches.facebook_user.invalid";

    private FacebookUser(string value) => Value = value;

    public string Value { get; }

    public static Result<FacebookUser> Create(string? value) =>
        ContactText.Facebook(value) is { } read
            ? new FacebookUser(read)
            : Error.Validation(InvalidCode, "It is not a user of Facebook, such as laesquina.palermo.");

    public static FacebookUser FromStorage(string value) => new(value);
}
