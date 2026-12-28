using Frappe.Businesses.Application.Businesses.CreateBusiness;
using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class BusinessTests
{
    [Test]
    public async Task WhoeverCreatesIt_IsItsPrimaryOwner_AndItIsOpen()
    {
        var (id, person) = (BusinessId.New(), new PersonId(Guid.CreateVersion7()));

        var business = Business.Create(id, person, BusinessBuilder.Now);

        await Assert.That(business.PrimaryOwnerId).IsEqualTo(person);
        await Assert.That(business.Owners.Single().PersonId).IsEqualTo(person);
        await Assert.That(business.Owners.Single().Since).IsEqualTo(BusinessBuilder.Now);
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Open);
        await Assert
            .That(((IAggregateRoot)business).DomainEvents.Single())
            .IsEqualTo(new BusinessCreated(id, person, BusinessBuilder.Now));
    }

    [Test]
    public async Task WhatIsTold_SaysWhichBusinessWhoAndWhen()
    {
        var (id, person) = (BusinessId.New(), new PersonId(Guid.CreateVersion7()));

        var told = new BusinessCreatedPublisher().Map(new(id, person, BusinessBuilder.Now));

        await Assert.That(told).IsEqualTo(new BusinessCreatedV1(id.Value, person.Value, BusinessBuilder.Now));
    }

    [Test]
    [Arguments(false, false, false, false, nameof(BusinessState.Open))]
    [Arguments(true, false, false, false, nameof(BusinessState.Closing))]
    [Arguments(false, true, false, false, nameof(BusinessState.Suspended))]
    [Arguments(true, true, false, false, nameof(BusinessState.Suspended))]
    [Arguments(true, false, true, false, nameof(BusinessState.Archived))]
    [Arguments(true, true, true, false, nameof(BusinessState.Archived))]
    [Arguments(true, true, true, true, nameof(BusinessState.Erased))]
    public async Task State_IsTheLastThingThatCannotBeUndone(
        bool isClosed,
        bool isSuspended,
        bool isArchived,
        bool isErased,
        string state
    )
    {
        BusinessLife life = new(At(isClosed), At(isClosed), At(isSuspended), At(isArchived), At(isErased));

        await Assert.That(life.State).IsEqualTo(Enum.Parse<BusinessState>(state));
    }

    private static DateTimeOffset? At(bool happened) => happened ? BusinessBuilder.Now : null;
}
