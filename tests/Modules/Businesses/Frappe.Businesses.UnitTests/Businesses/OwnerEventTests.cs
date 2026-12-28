using Frappe.Businesses.Application.Invitations.AcceptInvitation;
using Frappe.Businesses.Application.Invitations.InviteOwner;
using Frappe.Businesses.Application.Owners.LeaveBusiness;
using Frappe.Businesses.Application.Owners.RemoveOwner;
using Frappe.Businesses.Application.Transfers.AcceptOwnershipTransfer;
using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>What the other modules are told about the owners: which ones, never who they are.</summary>
public sealed class OwnerEventTests
{
    private readonly BusinessId _business = BusinessId.New();
    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());
    private readonly OwnerInvitationId _invitation = OwnerInvitationId.New();

    [Test]
    public async Task OwnerInvited_SaysWhichInvitationByWhomAndUntilWhen()
    {
        var expiresAt = BusinessBuilder.Now.AddDays(7);

        var told = new OwnerInvitedPublisher().Map(new(_business, _invitation, _juana, BusinessBuilder.Now, expiresAt));

        await Assert
            .That(told)
            .IsEqualTo(
                new OwnerInvitedV1(_business.Value, _invitation.Value, _juana.Value, BusinessBuilder.Now, expiresAt)
            );
    }

    [Test]
    public async Task OwnerAdded_SaysWhoCameIn()
    {
        var told = new OwnerAddedPublisher().Map(new(_business, _martin, _invitation, BusinessBuilder.Now));

        await Assert.That(told).IsEqualTo(new OwnerAddedV1(_business.Value, _martin.Value, BusinessBuilder.Now));
    }

    [Test]
    public async Task OwnerRemoved_SaysWhoIsOut_WhetherTheyLeftOrWereTakenOut()
    {
        var removed = new OwnerRemovedPublisher().Map(new(_business, _martin, _juana, BusinessBuilder.Now));
        var left = new OwnerLeftPublisher().Map(new(_business, _martin, BusinessBuilder.Now));

        await Assert.That(removed).IsEqualTo(new OwnerRemovedV1(_business.Value, _martin.Value, BusinessBuilder.Now));
        await Assert.That(left).IsEqualTo(removed);
    }

    [Test]
    public async Task OwnershipTransferred_SaysWhoWasAndWhoIsNow()
    {
        var told = new OwnershipTransferredPublisher().Map(new(_business, _juana, _martin, BusinessBuilder.Now));

        await Assert
            .That(told)
            .IsEqualTo(
                new OwnershipTransferredV1(
                    BusinessId: _business.Value,
                    PreviousOwnerId: _juana.Value,
                    PrimaryOwnerId: _martin.Value,
                    TransferredAt: BusinessBuilder.Now
                )
            );
    }
}
