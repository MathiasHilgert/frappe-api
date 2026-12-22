using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets.Events;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.PasswordResets;

/// <summary>
/// Somebody says they forgot the password of an address. It is made for any address, with an account or without one, so
/// that asking tells nothing. It stops counting once it is used, and with it every other one of the address there is by
/// then. It says so itself: neither the clocks of two replicas nor what becomes of the password bring it back. A password
/// that changes from a session closes none: whoever holds a session that is not theirs would otherwise keep the owner
/// out by changing it again and again.
/// </summary>
[NotAudited("Anybody can ask for one, and it is gone in a day. The password it changes is recorded.")]
internal sealed class PasswordReset : AggregateRoot<PasswordResetId>
{
    private PasswordReset(PasswordResetId id)
        : base(id) { }

    public Email? Email { get; private set; }

    /// <summary>From when it no longer counts; none while it does.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    public EmailCode Code { get; private set; } = null!;

    public static PasswordReset Request(PasswordResetId id, Email email, DateTimeOffset now)
    {
        PasswordReset reset = new(id) { Email = email, Code = EmailCode.First(now) };
        reset.Raise(new PasswordResetCodeDue(id));
        return reset;
    }

    public Result SendCodeAgain(DateTimeOffset now)
    {
        var sent = Code.SendAgain(now);
        if (sent.IsSuccess)
            Raise(new PasswordResetCodeDue(Id));

        return sent;
    }

    public Result CountTry(Guid attempt, DateTimeOffset now) => Code.CountTry(attempt, now);

    /// <summary>Somebody chooses a password with it, and nobody does again.</summary>
    public Result Use(DateTimeOffset now)
    {
        if (ClosedAt is not null)
            return CodeErrors.Rejected;

        ClosedAt = now;
        return Result.Success;
    }
}
