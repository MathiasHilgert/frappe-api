using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of TikTok, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed record TikTokUser : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxTikTokLength;
    public const string InvalidCode = "businesses.tiktok_user.invalid";

    private TikTokUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://tiktok.com/@{Value}";

    public static Result<TikTokUser> Create(string? value) =>
        ContactText.TikTok(value) is { } read
            ? new TikTokUser(read)
            : Error.Validation(InvalidCode, "It is not a user of TikTok, such as laesquina.");

    public static TikTokUser FromStorage(string value) => new(value);
}
