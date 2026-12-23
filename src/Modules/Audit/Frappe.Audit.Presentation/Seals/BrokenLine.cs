using System.Text.Json;
using Frappe.Audit.Domain.Seals;

namespace Frappe.Audit.Presentation.Seals;

/// <summary>Something that does not hold, as the commands show it.</summary>
internal static class BrokenLine
{
    private static readonly JsonSerializerOptions Lines = new(JsonSerializerDefaults.Web);

    public static string Of(BrokenSeal broken)
    {
        ArgumentNullException.ThrowIfNull(broken);
        return JsonSerializer.Serialize(
            new
            {
                seal = broken.Number.Value,
                broken.Problem,
                broken.Detail,
            },
            Lines
        );
    }
}
