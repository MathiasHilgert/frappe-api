using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets.Events;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.PasswordResets;

/// <summary>
/// Somebody says they forgot the password of an address. It is made for any address, with an account or without one, so
/// that asking tells nothing. It stops counting once it is used, or another one is after it was asked for.
/// </summary>
internal sealed class PasswordReset : AggregateRoot<PasswordResetId>
{
    private PasswordReset(PasswordResetId id, DateTimeOffset requestedAt)
        : base(id) => RequestedAt = requestedAt;

    public Email? Email { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public EmailCode Code { get; private set; } = null!;

    public static PasswordReset Request(PasswordResetId id, Email email, DateTimeOffset now)
    {
        PasswordReset reset = new(id, now) { Email = email, Code = EmailCode.First(now) };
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

    public Result CountTry(DateTimeOffset now) => Code.CountTry(now);
}
