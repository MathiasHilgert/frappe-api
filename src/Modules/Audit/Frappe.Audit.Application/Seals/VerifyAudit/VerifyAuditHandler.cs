using System.Security.Cryptography;
using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.VerifyAudit;

internal sealed class VerifyAuditHandler(
    IAuditSeals seals,
    SealCopier copier,
    SealCheck check,
    IVerificationRepository verifications,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<VerifyAudit, Result<AuditVerdict>>
{
    /// <summary>A day of them, and the hour in which it is asked.</summary>
    private const int Latest = 25;

    /// <summary>How many older ones are looked at each time: whoever changes one does not know when it will be.</summary>
    private const int Sample = 24;

    public async ValueTask<Result<AuditVerdict>> Handle(VerifyAudit command, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var last = await seals.LastAsync(cancellationToken);
        if (command.From is { Value: > 1 } from && from.Value > last)
            return SealErrors.NotYet(from.Value, last);

        var before = await verifications.LastBrokenAsync(cancellationToken);
        var numbers = NumbersOf(command, before, last);
        var found = await check.CheckAsync(
            numbers,
            await copier.FindLostAsync(last, cancellationToken),
            cancellationToken
        );
        if (command.To is null)
            found = found with { Broken = [.. found.Broken, .. await FindOutsideAsync(cancellationToken)] };

        // It was told when somebody started again, and is so for ever.
        List<BrokenSeal> broken =
        [
            .. found.Broken.Where(one => !string.Equals(one.Problem, ProblemCodes.Before, StringComparison.Ordinal)),
        ];
        var verification = Verification.Record(
            [.. numbers.Select(number => new SealNumber(number))],
            broken,
            before,
            now
        );
        verifications.Add(verification);
        var isWhole = broken.Count == 0 && verification.StillBroken.Count == 0;
        // One that was asked for a few of them says nothing of the rest.
        if (command.To is null && command.From is null or { Value: 1 } && isWhole)
            afterCommit.Run(() => AuditTelemetry.Verified(now));

        var latest = await seals.ListAsync(await seals.LastAsync(cancellationToken), 1, cancellationToken);
        return new AuditVerdict(numbers.Count, found, latest.Count == 0 ? null : latest[0].Reaches, seals.PublicKey);
    }

    private static List<long> NumbersOf(VerifyAudit command, IReadOnlyList<SealNumber> before, long last)
    {
        var to = Math.Min(command.To?.Value ?? last, last);
        if (command.From is { } from)
            return [.. SealCheck.Range(from.Value, to)];

        var latest = SealCheck.Range(Math.Max(1, to - Latest + 1), to).ToList();
        var older = to - latest.Count;
        // With fewer older ones than the sample, all of them.
        var sample =
            older <= Sample
                ? SealCheck.Range(1, older)
                : Enumerable.Range(0, Sample).Select(_ => RandomNumberGenerator.GetInt32(0, checked((int)older)) + 1L);
        // What did not hold is told each day until it does.
        var again = before.Select(number => number.Value).Where(number => number <= to);
        return [.. sample.Concat(latest).Concat(again).Distinct().Order()];
    }

    /// <summary>What no seal of the database tells: the ones that were taken away, and what none of them will reach.</summary>
    private async Task<IReadOnlyList<BrokenSeal>> FindOutsideAsync(CancellationToken cancellationToken)
    {
        List<BrokenSeal> broken = [];
        // Asked again: somebody may have sealed while this was reading.
        var last = await seals.LastAsync(cancellationToken);
        var lost = await copier.FindLostAsync(last, cancellationToken);
        if (lost is not null)
        {
            var detail = $"There are copies of {lost.Run - last} seals that are not here.";
            broken.Add(ProblemCodes.Of(new(lost.Run, AuditSealProblemKind.CopyAhead, detail)));
            broken.AddRange((await check.CheckLostAsync(last, lost, cancellationToken)).Broken);
        }

        broken.AddRange(await check.InspectAsync(lost, cancellationToken));
        return broken;
    }
}
