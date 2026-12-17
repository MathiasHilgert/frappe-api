using System.Diagnostics.Metrics;

namespace Frappe.Platform.Messaging.Sagas;

internal static class SagaTelemetry
{
    private static readonly Meter Meter = new("Frappe.Platform.Sagas");

    private static readonly Counter<long> Ignored = Meter.CreateCounter<long>(
        "frappe.platform.saga.ignored",
        description: "Messages dropped because their saga is unknown, completed or already started."
    );

    private static readonly Counter<long> Expired = Meter.CreateCounter<long>(
        "frappe.platform.saga.expired",
        description: "Sagas whose last timeout fired and left them open: they wait for a person. Alert on any."
    );

    public static void RecordIgnored(string saga, string reason) =>
        Ignored.Add(1, new("frappe.saga.name", saga), new("frappe.saga.ignored_reason", reason));

    public static void RecordExpired(string saga) =>
        Expired.Add(1, new KeyValuePair<string, object?>("frappe.saga.name", saga));
}
