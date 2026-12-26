using System.Globalization;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>Stream names cannot contain dots, so they are upper-case with underscores.</summary>
internal static class Names
{
    public const string AdvisoryStream = "FRAPPE_ADVISORIES";
    public const string ForwarderConsumer = "frappe-dlq-forwarder";
    public const string MaxDeliveriesAdvisories = "$JS.EVENT.ADVISORY.CONSUMER.MAX_DELIVERIES.>";
    public const string TerminatedAdvisories = "$JS.EVENT.ADVISORY.CONSUMER.MSG_TERMINATED.>";

    public const string ScheduleHeader = "Nats-Schedule";
    public const string ScheduleTargetHeader = "Nats-Schedule-Target";
    public const string TimeToLiveHeader = "Nats-TTL";
    public const string NeverExpires = "never";

    public static string Stream(string module) => "FRAPPE_" + module.ToUpperInvariant();

    public static string Subjects(string module) => $"{MessageDescriptor.SubjectPrefix}.{module}.>";

    public static string DeadLetterStream(string module) => "FRAPPE_DLQ_" + module.ToUpperInvariant();

    public static string DeadLetterSubject(string module) => $"{MessageDescriptor.SubjectPrefix}.dlq.{module}";

    /// <summary>One subject per scheduled message: publishing it again after a crash replaces it.</summary>
    public static string ScheduleSubject(string target, string messageId)
    {
        var module = target.Split('.')[1];
        return $"{MessageDescriptor.SubjectPrefix}.{module}.{MessageDescriptor.SchedulesSegment}.{messageId}";
    }

    public static string ScheduleAt(DateTimeOffset due) =>
        "@at " + due.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
}
