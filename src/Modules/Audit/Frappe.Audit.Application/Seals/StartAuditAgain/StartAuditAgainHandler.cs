using Frappe.Audit.Application.Ports;
using Frappe.Audit.Application.Seals.VerifyAudit;
using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.StartAuditAgain;

/// <summary>
/// It reads everything first. It is the last time the seals of a database that is no more can be compared, and whoever changed
/// the audit would start again to have it sealed as it is: how many did not hold is signed with the rest.
/// </summary>
internal sealed class StartAuditAgainHandler(
    IAuditSeals seals,
    SealCopier copier,
    SealCheck check,
    IVerificationRepository verifications,
    RetentionPolicy policy,
    TimeProvider time
) : ICommandHandler<StartAuditAgain, Result<RestartedAudit>>
{
    public async ValueTask<Result<RestartedAudit>> Handle(StartAuditAgain command, CancellationToken cancellationToken)
    {
        // Seals that were lost keep their numbers outside, and a number is never given twice.
        var last = await seals.LastAsync(cancellationToken);
        var newest = await copier.FindLostAsync(last, cancellationToken);
        var outside = newest?.Run ?? last;
        var allowed = await seals.CanStartAgainAsync(outside, cancellationToken);
        if (allowed.IsFailure)
            return allowed.Error;

        var numbers = SealCheck.Range(1, last).ToList();
        var there = await check.CheckAsync(numbers, newest, cancellationToken);
        var lost = await check.CheckLostAsync(last, newest, cancellationToken);
        // That it was restored is why this runs. What the lost seals say that is not here counts as any other: the database
        // cannot tell an entry that was lost from one that was taken.
        IReadOnlyList<BrokenSeal> broken =
        [
            .. there
                .Broken.Concat(lost.Broken)
                .Concat(await check.InspectAsync(newest, cancellationToken))
                .Where(one => !string.Equals(one.Problem, ProblemCodes.Restored, StringComparison.Ordinal)),
        ];
        var now = time.GetUtcNow();
        var started = await seals.StartAgainAsync(
            outside,
            broken.DistinctBy(one => one.Number).Count(),
            policy.Since(now),
            cancellationToken
        );
        if (started.IsFailure)
            return started.Error;

        // Its copy is of the next run of the job: nothing that fails from here on may take away what was found.
        verifications.Add(Verification.Record([.. numbers.Select(number => new SealNumber(number))], broken, [], now));
        return new RestartedAudit(new(started.Value.Run), broken);
    }
}
