using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.SealAudit;

/// <summary>
/// The seal is committed first, by the role that may, and then copied. Whatever stops in between, the next run copies the
/// ones that are missing at the end. One that is missing before another is not copied again: somebody took it away, and the
/// verification says so.
/// </summary>
internal sealed class SealAuditHandler(
    IAuditSeals seals,
    SealCopier copier,
    RetentionPolicy policy,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<SealAudit, Result>
{
    public async ValueTask<Result> Handle(SealAudit command, CancellationToken cancellationToken)
    {
        // A database that was taken back to an earlier moment would give the number of a seal it lost to another.
        var last = await seals.LastAsync(cancellationToken);
        if (await copier.FindLostAsync(last, cancellationToken) is { } lost)
            return SealErrors.CopyAhead(lost.Run);

        var added = await seals.SealAsync(policy.Since(time.GetUtcNow()), cancellationToken);
        if (added.IsFailure)
            return added.Error;

        // How far it reaches and not when it was made: a transaction that stays open leaves everything after it out.
        if (added.Value.Reaches is { } reaches)
            afterCommit.Run(() => AuditTelemetry.Sealed(reaches));

        return await copier.CopyAsync(added.Value.Run, cancellationToken);
    }
}
