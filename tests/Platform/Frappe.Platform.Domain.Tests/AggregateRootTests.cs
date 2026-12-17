using TUnit.Assertions.Enums;

namespace Frappe.Platform.Domain.Tests;

public sealed class AggregateRootTests
{
    [Test]
    public async Task Rename_Twice_RecordsBothEventsInOrder()
    {
        var sample = new Sample(SampleId.New());
        IDomainEvent[] expected = [new SampleRenamed(sample.Id, "first"), new SampleRenamed(sample.Id, "second")];

        sample.Rename("first");
        sample.Rename("second");

        await Assert.That(sample.DomainEvents.ToArray()).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task ClearDomainEvents_AfterRaising_LeavesNoPendingEvents()
    {
        var sample = new Sample(SampleId.New());
        sample.Rename("first");

        ((IAggregateRoot)sample).ClearDomainEvents();

        await Assert.That(sample.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task Version_OfNewAggregate_IsZero()
    {
        var sample = new Sample(SampleId.New());

        var version = sample.Version;

        await Assert.That(version).IsEqualTo(0L);
    }

    [Test]
    public async Task Equals_SameTypeAndId_IsEqual()
    {
        var id = SampleId.New();

        var equal = new Sample(id).Equals(new Sample(id));

        await Assert.That(equal).IsTrue();
    }

    [Test]
    public async Task Equals_SameTypeAndDifferentId_IsNotEqual()
    {
        var first = new Sample(SampleId.New());

        var equal = first.Equals(new Sample(SampleId.New()));

        await Assert.That(equal).IsFalse();
    }

    [Test]
    public async Task Equals_DifferentTypeAndSameId_IsNotEqual()
    {
        var id = SampleId.New();

        var equal = new Sample(id).Equals(new OtherSample(id));

        await Assert.That(equal).IsFalse();
    }

    [Test]
    public async Task GetHashCode_SameTypeAndId_IsEqual()
    {
        var id = SampleId.New();

        var hashes = (new Sample(id).GetHashCode(), new Sample(id).GetHashCode());

        await Assert.That(hashes.Item1).IsEqualTo(hashes.Item2);
    }
}
