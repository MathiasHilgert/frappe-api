using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Recoveries;

/// <summary>That somebody who runs the platform gave an account back to whoever had it, why, and who did it.</summary>
internal sealed class AccountRecovery : AggregateRoot<AccountRecoveryId>
{
    private AccountRecovery(
        AccountRecoveryId id,
        SubjectId subjectId,
        EmailChangeId emailChangeId,
        DateTimeOffset? takenAt,
        DateTimeOffset recoveredAt
    )
        : base(id)
    {
        SubjectId = subjectId;
        EmailChangeId = emailChangeId;
        TakenAt = takenAt;
        RecoveredAt = recoveredAt;
    }

    public SubjectId SubjectId { get; private set; }

    /// <summary>The change that was undone.</summary>
    public EmailChangeId EmailChangeId { get; private set; }

    /// <summary>
    /// When whoever had it took it. The change that says so is forgotten in time, and this stays. None in what was
    /// recorded before it was kept.
    /// </summary>
    public DateTimeOffset? TakenAt { get; private set; }

    public OperatorNote? Reason { get; private set; }

    /// <summary>Who ran the command, as they said it.</summary>
    public OperatorNote? Operator { get; private set; }

    public DateTimeOffset RecoveredAt { get; private set; }

    public static AccountRecovery Record(
        AccountRecoveryId id,
        EmailChange undone,
        OperatorNote reason,
        OperatorNote by,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(undone);
        return new(id, undone.SubjectId, undone.Id, undone.ConfirmedAt, now) { Reason = reason, Operator = by };
    }
}
