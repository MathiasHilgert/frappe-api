using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>A user of TikTok, without the <c>@</c>.</summary>
internal sealed record TikTokUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxTikTokLength;
    public const string InvalidCode = "branches.tiktok_user.invalid";

    private TikTokUser(string value) => Value = value;

    public string Value { get; }

    public static Result<TikTokUser> Create(string? value) =>
        ContactText.TikTok(value) is { } read
            ? new TikTokUser(read)
            : Error.Validation(InvalidCode, "It is not a user of TikTok, such as laesquina.palermo.");

    public static TikTokUser FromStorage(string value) => new(value);
}
