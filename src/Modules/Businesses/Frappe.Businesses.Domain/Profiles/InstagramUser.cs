using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of Instagram, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed record InstagramUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxInstagramLength;
    public const string InvalidCode = "businesses.instagram_user.invalid";

    private InstagramUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://instagram.com/{Value}";

    public static Result<InstagramUser> Create(string? value) =>
        ContactText.Instagram(value) is { } read
            ? new InstagramUser(read)
            : Error.Validation(InvalidCode, "It is not a user of Instagram, such as laesquina.");

    public static InstagramUser FromStorage(string value) => new(value);
}
