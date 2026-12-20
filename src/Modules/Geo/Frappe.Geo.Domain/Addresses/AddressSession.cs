using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Addresses;

/// <summary>
/// A value a client makes up per form, sent with every text of it. A provider that bills by session counts them as
/// one.
/// </summary>
internal readonly record struct AddressSession(string Value) : IValueObject<string>
{
    /// <summary>The longest session the strictest provider takes.</summary>
    public const int LongestLength = 36;

    public static Result<AddressSession?> Create(string? session)
    {
        if (string.IsNullOrEmpty(session))
            return Result.Of<AddressSession?>(null);

        var isOne =
            session.Length <= LongestLength
            && session.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_');
        return isOne ? Result.Of<AddressSession?>(new AddressSession(session)) : AddressErrors.SessionInvalid;
    }
}
