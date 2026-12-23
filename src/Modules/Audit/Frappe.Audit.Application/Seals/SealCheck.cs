using Frappe.Audit.Application.Ports;
using Frappe.Audit.Application.Seals.VerifyAudit;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Audit.Application.Seals;

/// <summary>Compares seals with what they cover and with their copies.</summary>
internal sealed class SealCheck(
    IAuditSeals seals,
    ISealCopies copies,
    IAbsencesQueryService absences,
    TimeProvider time
)
{
    private static readonly AuditSealCheck Whole = new([], IsCompared: true, []);

    public static IEnumerable<long> Range(long from, long to)
    {
        for (var number = from; number <= to; number++)
            yield return number;
    }

    /// <summary>The seals there are.</summary>
    /// <param name="numbers">Which ones.</param>
    /// <param name="newest">The last of the ones the database lost.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public Task<CheckedSeals> CheckAsync(
        IEnumerable<long> numbers,
        AuditSeal? newest,
        CancellationToken cancellationToken
    ) =>
        CheckEachAsync(
            numbers,
            (number, known) => VerifyAsync(number, known, newest, cancellationToken),
            cancellationToken
        );

    /// <summary>The ones the database lost and there are copies of.</summary>
    /// <param name="last">The last one it has.</param>
    /// <param name="newest">The last of them.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<CheckedSeals> CheckLostAsync(long last, AuditSeal? newest, CancellationToken cancellationToken)
    {
        if (newest is null)
            return new([], OnlySigned: 0, []);

        return await CheckEachAsync(
            Range(last + 1, newest.Run),
            (number, known) => VerifyLostAsync(number, known, newest, cancellationToken),
            cancellationToken
        );
    }

    /// <summary>What no seal tells.</summary>
    public async Task<IReadOnlyList<BrokenSeal>> InspectAsync(AuditSeal? newest, CancellationToken cancellationToken) =>
        [.. (await seals.InspectAsync(newest, cancellationToken)).Select(ProblemCodes.Of)];

    private async Task<CheckedSeals> CheckEachAsync(
        IEnumerable<long> numbers,
        Func<long, AuditAbsences, Task<AuditSealCheck>> check,
        CancellationToken cancellationToken
    )
    {
        var known = await absences.ReadAsync(time.GetUtcNow(), cancellationToken);
        List<BrokenSeal> broken = [];
        HashSet<ActorReference> erased = [];
        var onlySigned = 0;
        foreach (var number in numbers)
        {
            var found = await check(number, known);
            if (found.Problems.Count > 0)
            {
                // Somebody may have been erased while this was reading: it is written down before anything is emptied.
                known = await absences.ReadAsync(time.GetUtcNow(), cancellationToken);
                found = await check(number, known);
            }

            broken.AddRange(found.Problems.Select(ProblemCodes.Of));
            erased.UnionWith(found.Erased);
            onlySigned += found.IsCompared || found.Problems.Count > 0 ? 0 : 1;
        }

        return new(broken, onlySigned, erased);
    }

    private async Task<AuditSealCheck> VerifyAsync(
        long number,
        AuditAbsences known,
        AuditSeal? newest,
        CancellationToken cancellationToken
    )
    {
        var found = await seals.VerifyAsync(number, known, newest, cancellationToken);
        // One that does not hold says enough. That the database was restored says nothing of it.
        if (found.Problems.Any(problem => problem.Kind != AuditSealProblemKind.Restored))
            return found;

        return await DifferenceAsync(number, cancellationToken) is { } difference
            ? found with
            {
                Problems = [.. found.Problems, difference],
            }
            : found;
    }

    private async Task<AuditSealCheck> VerifyLostAsync(
        long number,
        AuditAbsences known,
        AuditSeal newest,
        CancellationToken cancellationToken
    ) =>
        await copies.FindAsync(number, cancellationToken) is { } copy && seals.IsSigned(copy)
            ? await seals.VerifyLostAsync(copy, known, newest, cancellationToken)
            : Whole;

    /// <summary>Whether a seal that holds is the one that was copied: one that was made again holds too.</summary>
    private async Task<AuditSealProblem?> DifferenceAsync(long number, CancellationToken cancellationToken)
    {
        var here = await seals.ListAsync(number, 1, cancellationToken);
        // Its number was given to a seal the database lost when it was taken back, and somebody started again after that.
        if (here.Count == 0 || here[0].Run != number)
            return null;

        var outside = await copies.FindAsync(number, cancellationToken);
        if (outside is null)
        {
            // The next run of the job makes the copy of the one whoever starts again leaves.
            var isToCome = here[0].IsRestart && await seals.LastAsync(cancellationToken) == number;
            return isToCome
                ? null
                : new(number, AuditSealProblemKind.CopyMissing, "It has no copy outside the database.");
        }

        return outside.IsSameAs(here[0])
            ? null
            : new(number, AuditSealProblemKind.CopyDiffers, "Its copy outside says something else.");
    }
}
