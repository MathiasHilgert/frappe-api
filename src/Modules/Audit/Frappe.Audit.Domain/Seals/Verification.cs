using Frappe.Audit.Domain.Seals.Events;
using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Seals;

/// <summary>That the audit was compared with its seals, and how it was found.</summary>
internal sealed class Verification : AggregateRoot<VerificationId>
{
    /// <summary>How many broken seals are told apart: a history that was rewritten is told of with fewer.</summary>
    private const int MostTold = 20;

    /// <summary>How many are read again each day.</summary>
    private const int MostKept = 100;

    private Verification(
        VerificationId id,
        int seals,
        int broken,
        IReadOnlyList<SealNumber> stillBroken,
        DateTimeOffset verifiedAt
    )
        : base(id)
    {
        Seals = seals;
        Broken = broken;
        StillBroken = stillBroken;
        VerifiedAt = verifiedAt;
    }

    /// <summary>How many seals were read.</summary>
    public int Seals { get; private set; }

    /// <summary>How many of them do not hold.</summary>
    public int Broken { get; private set; }

    /// <summary>
    /// The ones that are known not to hold, also when nobody read them this time. They are read each day until they do.
    /// </summary>
    public IReadOnlyList<SealNumber> StillBroken { get; private set; }

    public DateTimeOffset VerifiedAt { get; private set; }

    /// <summary>Says how some seals were found.</summary>
    /// <param name="read">The seals that were read.</param>
    /// <param name="broken">What does not hold.</param>
    /// <param name="before">The ones that did not hold before.</param>
    /// <param name="now">When.</param>
    public static Verification Record(
        IReadOnlyCollection<SealNumber> read,
        IReadOnlyList<BrokenSeal> broken,
        IReadOnlyList<SealNumber> before,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(broken);
        ArgumentNullException.ThrowIfNull(before);
        var numbers = broken.GroupBy(one => one.Number).ToList();
        // What is found before there is any seal is of none, and none can be read again for it.
        List<SealNumber> still =
        [
            .. numbers
                .Select(number => number.Key)
                .Where(number => number.Value > 0)
                .Union(before.Except(read))
                .Take(MostKept),
        ];
        var verification = new Verification(VerificationId.New(), read.Count, numbers.Count, still, now);
        // One that was told is still read each day, and wakes nobody up again.
        foreach (var number in numbers.Where(number => !before.Contains(number.Key)).Take(MostTold))
            verification.Raise(new SealBroken(number.Key, number.First().Problem, now));

        return verification;
    }
}
