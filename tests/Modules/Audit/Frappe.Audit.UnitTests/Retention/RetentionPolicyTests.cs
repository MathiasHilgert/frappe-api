using Frappe.Audit.Domain.Retention;

namespace Frappe.Audit.UnitTests.Retention;

public sealed class RetentionPolicyTests
{
    private static readonly RetentionPolicy Policy = new(
        Activity: TimeSpan.FromDays(40),
        Access: TimeSpan.FromDays(41),
        Address: TimeSpan.FromDays(42),
        Device: TimeSpan.FromDays(43)
    );

    [Test]
    [Arguments(nameof(KeptKind.Activity), 40)]
    [Arguments(nameof(KeptKind.Access), 41)]
    [Arguments(nameof(KeptKind.Address), 42)]
    [Arguments(nameof(KeptKind.Device), 43)]
    public async Task Period_IsOver_WhenItsLastMomentIs(string kind, int days)
    {
        KeptPeriod period = new(Enum.Parse<KeptKind>(kind), new(2026, 1, 5));
        var over = new DateTimeOffset(period.Ends, TimeOnly.MinValue, TimeSpan.Zero).AddDays(days);

        await Assert.That(Policy.IsOver(period, over)).IsTrue();
        await Assert.That(Policy.IsOver(period, over.AddTicks(-1))).IsFalse();
        await Assert.That(Policy.KeptSince(period.Kind, over)).IsEqualTo(over.AddDays(-days));
    }

    [Test]
    public async Task KindNobodyDecidedAbout_IsNotEndedByMistake()
    {
        await Assert
            .That(() => Policy.KeptSince((KeptKind)99, DateTimeOffset.UnixEpoch))
            .Throws<ArgumentOutOfRangeException>();
    }
}
