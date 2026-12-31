namespace Frappe.Platform.Primitives.Tests;

public sealed class KeptTimeTests
{
    /// <summary>The clock of the system says one that is not whole nine times of ten.</summary>
    [Test]
    public async Task EveryInstant_IsAWholeMicrosecond_OfNow()
    {
        var before = TimeProvider.System.GetUtcNow().AddMicroseconds(-1);
        DateTimeOffset[] instants = [.. Enumerable.Range(0, 200).Select(_ => KeptTime.Instance.GetUtcNow())];

        await Assert.That(instants.Where(now => now.Ticks % TimeSpan.TicksPerMicrosecond != 0)).IsEmpty();
        await Assert.That(instants.All(now => now >= before && now <= TimeProvider.System.GetUtcNow())).IsTrue();
    }
}
