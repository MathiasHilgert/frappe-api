using System.Diagnostics.Metrics;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>What waits and what was given up on. Every replica reports the same queues, so read them with max, not sum.</summary>
internal static class BacklogTelemetry
{
    public const string MeterName = "Frappe.Platform.Messaging";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Gauge<double> OutboxAge = Meter.CreateGauge<double>(
        "frappe.platform.outbox.oldest_age",
        unit: "s",
        description: "Age of the oldest message waiting in a module's outbox; zero when none waits."
    );

    private static readonly Gauge<long> DeadLetters = Meter.CreateGauge<long>(
        "frappe.platform.dead_letters.waiting",
        description: "Messages in a module's dead-letter stream."
    );

    private static readonly Gauge<double> DeadLetterAge = Meter.CreateGauge<double>(
        "frappe.platform.dead_letters.oldest_age",
        unit: "s",
        description: "Age of the oldest message in a module's dead-letter stream; zero when there is none."
    );

    private static readonly Counter<long> DeadLettered = Meter.CreateCounter<long>(
        "frappe.platform.dead_letters.added",
        description: "Messages a consumer gave up on, by consumer."
    );

    public static void RecordOutbox(string module, TimeSpan oldest) =>
        OutboxAge.Record(Math.Max(0, oldest.TotalSeconds), Module(module));

    public static void RecordDeadLetters(string module, long waiting, TimeSpan oldest)
    {
        DeadLetters.Record(waiting, Module(module));
        DeadLetterAge.Record(Math.Max(0, oldest.TotalSeconds), Module(module));
    }

    public static void RecordDeadLettered(string module, string consumer) =>
        DeadLettered.Add(1, Module(module), new("frappe.messaging.consumer", consumer));

    private static KeyValuePair<string, object?> Module(string module) => new("frappe.module", module);
}
