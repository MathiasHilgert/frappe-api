using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges.Events;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.EmailChanges;

/// <summary>
/// Somebody who is signed in wants another address. The one they have stays until the code sent to the new one proves
/// it. The one they had is kept for a while, so the account can be given back to whoever reads it. One nobody confirmed is
/// forgotten when every session of theirs ends: whoever asked may have been somebody else, whose mail is still a genuine
/// one that the owner may answer.
/// </summary>
internal sealed class EmailChange : AggregateRoot<EmailChangeId>
{
    /// <summary>How long an account can be given back after its address changed.</summary>
    public static readonly TimeSpan GiveBackPeriod = TimeSpan.FromDays(30);

    private EmailChange(EmailChangeId id, SubjectId subjectId)
        : base(id) => SubjectId = subjectId;

    public SubjectId SubjectId { get; private set; }

    public Email? NewEmail { get; private set; }

    /// <summary>The address the account had; none until the change is confirmed.</summary>
    public Email? PreviousEmail { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public EmailCode Code { get; private set; } = null!;

    public static EmailChange Request(EmailChangeId id, SubjectId subject, Email email, DateTimeOffset now)
    {
        EmailChange change = new(id, subject) { NewEmail = email, Code = EmailCode.First(now) };
        change.Raise(new EmailChangeCodeDue(id));
        return change;
    }

    public Result SendCodeAgain(DateTimeOffset now)
    {
        var sent = Code.SendAgain(now);
        if (sent.IsSuccess)
            Raise(new EmailChangeCodeDue(Id));

        return sent;
    }

    public Result CountTry(Guid attempt, DateTimeOffset now) => Code.CountTry(attempt, now);

    public void Confirm(Email previous, DateTimeOffset now)
    {
        PreviousEmail = previous;
        ConfirmedAt = now;
        Raise(new EmailChanged(Id));
    }
}
