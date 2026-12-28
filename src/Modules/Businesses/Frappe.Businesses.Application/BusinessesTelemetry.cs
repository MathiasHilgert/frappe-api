using System.Diagnostics.Metrics;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Businesses.Application;

/// <summary>
/// The module's own metric, and the alerts on it and on the counters of its events. No label holds a business or a person.
/// </summary>
// Every request of a business asks who its owners are, and when that fails the answer is the one of a business that does
// not exist: no other alert sees it. A request asks up to four times before it gives up, so four that failed are one
// request, and it fires when most of them fail. With the whole database down nobody gets this far, and the errors of the
// server tell it.
[Alert(
    "FrappeBusinessesOwnershipUnreadable",
    "Sessions are read and who owns a business is not: nobody can work in theirs. Look at the locks and the rights of businesses.owners and businesses.businesses.",
    Expression = """
        sum(increase(frappe_businesses_ownership_reads_total{frappe_businesses_ownership_answered="false"}[3m]))
          > 4 * (sum(increase(frappe_businesses_ownership_reads_total{frappe_businesses_ownership_answered="true"}[3m])) or vector(0))
        """,
    For = "2m",
    Severity = AlertSeverity.Page
)]
// With few of them, a day with ten friends is many times the usual: under the floor nobody has to look.
[Alert(
    "FrappeBusinessesOddCreation",
    "{{ $value | humanize }} businesses were created in an hour, far above the usual of the week: somebody may be making them up.",
    Expression = """
        sum(increase(frappe_businesses_business_created_total[1h])) > 20
          and sum(increase(frappe_businesses_business_created_total[1h]))
            > 5 * sum(increase(frappe_businesses_business_created_total[7d])) / 168
        """
)]
// Against the ones that ended, and not the ones sent: an invitation lives for a week, and it may be sent again. Each start
// of a host is another counter, and in a week there are many, most of them with one or two: what each had when it appeared
// counts too.
[Alert(
    "FrappeBusinessesInvitationsIgnored",
    "Fewer than one in ten invitations that ended this week were accepted: the mails may not arrive, or their link may not work.",
    Expression = $"{EndedInAWeek} >= 50 and {EndedInAWeek} > 10 * {AcceptedInAWeek}"
)]
internal static class BusinessesTelemetry
{
    public const string MeterName = "Frappe.Businesses";

    private const string Accepted = "frappe_businesses_owner_invitation_accepted_total";
    private const string Declined = "frappe_businesses_owner_invitation_declined_total";
    private const string Expired = "frappe_businesses_owner_invitation_expired_total";

    private const string AcceptedInAWeek =
        $"(sum((last_over_time({Accepted}[7d]) unless last_over_time({Accepted}[7d] offset 7d)) or increase({Accepted}[7d])) or vector(0))";

    private const string DeclinedInAWeek =
        $"(sum((last_over_time({Declined}[7d]) unless last_over_time({Declined}[7d] offset 7d)) or increase({Declined}[7d])) or vector(0))";

    private const string ExpiredInAWeek =
        $"(sum((last_over_time({Expired}[7d]) unless last_over_time({Expired}[7d] offset 7d)) or increase({Expired}[7d])) or vector(0))";

    private const string EndedInAWeek = $"({AcceptedInAWeek} + {DeclinedInAWeek} + {ExpiredInAWeek})";

    private const string Answered = "frappe.businesses.ownership.answered";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> OwnershipReads = Meter.CreateCounter<long>(
        "frappe.businesses.ownership.reads",
        description: "Times it was read whether somebody owns a business, by whether the database answered."
    );

    public static void OwnershipRead(bool answered) =>
        OwnershipReads.Add(1, new KeyValuePair<string, object?>(Answered, answered));
}
