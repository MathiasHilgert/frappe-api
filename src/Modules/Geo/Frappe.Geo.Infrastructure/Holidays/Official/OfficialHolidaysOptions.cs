using System.ComponentModel.DataAnnotations;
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

    /// <summary>
    /// How long one file may take, from the request to its last byte. A source that sends its headers and then
    /// stalls would otherwise hold the job, and every year and country after it.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
