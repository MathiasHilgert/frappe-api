using System.Buffers.Text;
using System.Text;
using System.Text.Json;

namespace Frappe.Geo.Infrastructure.Addresses.Georef;

/// <summary>
/// What Georef needs to find an address again: it has no id for one, so the reference is the street and number it
/// normalised and the official code of the locality, which together ask for that address and no other.
/// </summary>
/// <param name="Address">The street and number, as Georef wrote them.</param>
/// <param name="Locality">The official code of the locality.</param>
internal sealed record GeorefReference(string Address, string Locality)
{
    private const int LongestAddress = 200;
    private const int LongestCode = 20;

    /// <summary>
    /// The reference a text holds; none when it is not one this class writes. The caller holds the text, so what it
    /// decodes to is held to the same rules as a text that is typed.
    /// </summary>
    public static GeorefReference? Parse(string text)
    {
        try
        {
            var parts = JsonSerializer.Deserialize<string[]>(Base64Url.DecodeFromChars(text));
            if (parts is not [{ Length: > 0 and <= LongestAddress } address, { Length: > 0 and <= LongestCode } code])
                return null;

            return !address.Any(char.IsControl) && code.All(char.IsAsciiDigit) ? new(address, code) : null;
        }
        catch (Exception failure) when (failure is FormatException or JsonException)
        {
            return null;
        }
    }

    public override string ToString() =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[] { Address, Locality })));
}
