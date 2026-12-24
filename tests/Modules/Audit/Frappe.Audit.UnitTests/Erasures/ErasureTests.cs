using Frappe.Audit.Domain;
using Frappe.Audit.Domain.Erasures;
using Frappe.Audit.Domain.Erasures.Events;

namespace Frappe.Audit.UnitTests.Erasures;

public sealed class ErasureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly AuditKey Kind = AuditKey.FromStorage("user");
    private static readonly AuditKey Key = AuditKey.FromStorage("7");

    [Test]
    public async Task ErasureThatStarted_SaysOfWhom_AndTellsNobodyYet()
    {
        var erasure = Erasure.Start(ErasureId.New(), Kind, Key, "signed", Now);

        await Assert.That(erasure.ActorKind).IsEqualTo(Kind);
        await Assert.That(erasure.ActorKey).IsEqualTo(Key);
        await Assert.That(erasure.Signature).IsEqualTo("signed");
        await Assert.That(erasure.StartedAt).IsEqualTo(Now);
        await Assert.That(erasure.Entries).IsNull();
        await Assert.That(erasure.ErasedAt).IsNull();
        await Assert.That(erasure.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task ErasureThatFinished_IsToldOnce()
    {
        var erasure = Erasure.Start(ErasureId.New(), Kind, Key, "signed", Now);

        erasure.Finish(entries: 3, "signed again", Now.AddMinutes(1));
        erasure.Finish(entries: 0, "signed once more", Now.AddMinutes(2));

        await Assert.That(erasure.Entries).IsEqualTo(3);
        // It covers until it ended, and no further when it is said again.
        await Assert.That(erasure.Signature).IsEqualTo("signed again");
        await Assert.That(erasure.ErasedAt).IsEqualTo(Now.AddMinutes(1));
        await Assert.That(erasure.DomainEvents.Single()).IsEqualTo(new ActorErased(Kind, Key, Now.AddMinutes(1)));
    }
}
