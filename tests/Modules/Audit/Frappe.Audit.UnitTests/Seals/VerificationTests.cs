using Frappe.Audit.Domain.Seals;
using Frappe.Audit.Domain.Seals.Events;

namespace Frappe.Audit.UnitTests.Seals;

public sealed class VerificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task AuditThatIsWhole_TellsNobody()
    {
        var verification = Verification.Record(Numbers(24), [], [], Now);

        await Assert.That(verification.Seals).IsEqualTo(24);
        await Assert.That(verification.Broken).IsEqualTo(0);
        await Assert.That(verification.VerifiedAt).IsEqualTo(Now);
        await Assert.That(verification.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task SealWithSeveralProblems_IsToldOnce_ByTheFirst()
    {
        var verification = Verification.Record(
            Numbers(24),
            [Broken(3, "chain"), Broken(3, "forged"), Broken(5, "missing")],
            [],
            Now
        );

        await Assert.That(verification.Broken).IsEqualTo(2);
        await Assert
            .That(verification.DomainEvents.Cast<SealBroken>())
            .IsEquivalentTo([new SealBroken(new(3), "chain", Now), new SealBroken(new(5), "missing", Now)]);
    }

    /// <summary>A history that was rewritten breaks thousands: they are counted, and twenty are enough to wake somebody up.</summary>
    [Test]
    public async Task ManySealsBroken_AreAllCounted_AndTwentyAreTold()
    {
        var verification = Verification.Record(
            Numbers(50),
            [.. Enumerable.Range(1, 21).Select(number => Broken(number, "chain"))],
            [],
            Now
        );

        await Assert.That(verification.Broken).IsEqualTo(21);
        await Assert.That(verification.DomainEvents.Count).IsEqualTo(20);
    }

    /// <summary>One that did not hold is not forgotten because nobody read it today.</summary>
    [Test]
    public async Task SealThatDidNotHold_IsKnownUntilItIsReadAgain_AndHolds()
    {
        var one = Verification.Record(Numbers(5), [Broken(2, "count"), Broken(4, "count")], [], Now);

        var few = Verification.Record([new(4)], [], one.StillBroken, Now);
        var all = Verification.Record(Numbers(5), [], few.StillBroken, Now);

        await Assert.That(one.StillBroken).IsEquivalentTo([new SealNumber(2), new SealNumber(4)]);
        await Assert.That(few.StillBroken).IsEquivalentTo([new SealNumber(2)]);
        await Assert.That(few.Broken).IsEqualTo(0);
        await Assert.That(all.StillBroken).IsEmpty();
    }

    /// <summary>Nobody may be able to put it right, and what breaks next has to wake somebody up again.</summary>
    [Test]
    public async Task SealThatWasTold_WakesNobodyUpAgain()
    {
        var again = Verification.Record(Numbers(5), [Broken(2, "count"), Broken(4, "count")], [new(2)], Now);

        await Assert.That(again.DomainEvents.Single()).IsEqualTo(new SealBroken(new(4), "count", Now));
        await Assert.That(again.StillBroken.Count).IsEqualTo(2);
    }

    private static List<SealNumber> Numbers(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new SealNumber(number))];

    private static BrokenSeal Broken(long number, string problem) => new(new(number), problem, "Where.");
}
