using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>A user of Instagram, without the <c>@</c>.</summary>
internal sealed record InstagramUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxInstagramLength;
    public const string InvalidCode = "branches.instagram_user.invalid";

    private InstagramUser(string value) => Value = value;

    public string Value { get; }

    public static Result<InstagramUser> Create(string? value) =>
        ContactText.Instagram(value) is { } read
            ? new InstagramUser(read)
            : Error.Validation(InvalidCode, "It is not a user of Instagram, such as laesquina.palermo.");

    public static InstagramUser FromStorage(string value) => new(value);
}
