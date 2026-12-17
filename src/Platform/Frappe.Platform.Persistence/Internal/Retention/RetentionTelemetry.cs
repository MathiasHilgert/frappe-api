using System.Diagnostics.Metrics;

namespace Frappe.Platform.Persistence.Internal.Retention;

internal static class RetentionTelemetry
{
    private static readonly Meter Meter = new("Frappe.Platform.Retention");

    private static readonly Counter<long> Deleted = Meter.CreateCounter<long>(
        "frappe.platform.retention.deleted",
        description: "Rows deleted by the retention jobs, by table."
    );

    private static readonly Counter<long> Behind = Meter.CreateCounter<long>(
        "frappe.platform.retention.behind",
        description: "Ticks that reached their limit with rows left to delete, by table. An alert fires when it keeps growing."
    );

    public static void Record(string table, int deleted, bool behind)
    {
        KeyValuePair<string, object?> tag = new("frappe.table", table);
        Deleted.Add(deleted, tag);
        if (behind)
            Behind.Add(1, tag);
    }
}
