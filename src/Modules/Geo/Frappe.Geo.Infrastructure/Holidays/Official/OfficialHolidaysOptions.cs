using Frappe.Platform.Dependencies;

namespace Frappe.Geo.Infrastructure.Holidays.Official;

/// <summary>Where each country publishes its official holiday file, under one address.</summary>
internal sealed class OfficialHolidaysOptions : GatewayOptions
{
    public const string Section = "Geo:Holidays:Official";

    /// <summary>
    /// The path of each country's file, relative to the address or a whole address of its own, with <c>{year}</c>
    /// where the year goes. A country with none has its holidays from its rules only.
    /// </summary>
    public Dictionary<string, string> Paths { get; init; } = new(StringComparer.Ordinal);
}
