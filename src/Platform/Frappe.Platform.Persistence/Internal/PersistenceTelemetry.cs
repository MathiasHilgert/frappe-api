using System.Diagnostics;

namespace Frappe.Platform.Persistence.Internal;

internal static class PersistenceTelemetry
{
    public const string Name = "Frappe.Platform.Persistence";

    public static readonly ActivitySource Source = new(Name);
}
