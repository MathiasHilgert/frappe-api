using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A page or a user of Facebook, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed record FacebookUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxFacebookLength;
    public const string InvalidCode = "businesses.facebook_user.invalid";

    private FacebookUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://facebook.com/{Value}";

    public static Result<FacebookUser> Create(string? value) =>
        ContactText.Facebook(value) is { } read
            ? new FacebookUser(read)
            : Error.Validation(InvalidCode, "It is not a user of Facebook, such as laesquina.");

    public static FacebookUser FromStorage(string value) => new(value);
}
