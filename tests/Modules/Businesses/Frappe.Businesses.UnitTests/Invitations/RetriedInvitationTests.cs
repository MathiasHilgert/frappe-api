using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Application.Invitations.InviteOwner;
using Frappe.Businesses.Application.Invitations.SendInvitationAgain;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Businesses.UnitTests.Invitations;

/// <summary>The platform runs a request twice when it loses the connection. The person has one mail left.</summary>
public sealed class RetriedInvitationTests
{
    private static readonly PersonId Juana = new(Guid.CreateVersion7());
    private static readonly InvitedEmail Martin = InvitedEmail.Create("martin@example.com").Value;

    [Test]
    public async Task InvitationThatWasRolledBack_IsMade_WithTheMailItAlreadyTook()
    {
        World world = new(mails: 1);

        var lost = await world.InviteAsync();
        world.RollBack();
        var answered = await world.InviteAsync();

        await Assert.That(lost.IsSuccess).IsTrue();
        await Assert.That(answered.IsSuccess).IsTrue();
        await Assert.That(world.Business.Invitations).Count().IsEqualTo(1);
    }

    [Test]
    public async Task LinkThatWasRolledBack_IsSent_WithTheMailItAlreadyTook()
    {
        World world = new(mails: 1);
        var invitation = world.Business.Invite(Juana, Martin, isOwner: false, BusinessBuilder.Now).Value;

        var lost = await world.SendAgainAsync(invitation.Id);
        var answered = await world.SendAgainAsync(invitation.Id);

        await Assert.That(lost.IsSuccess).IsTrue();
        await Assert.That(answered.IsSuccess).IsTrue();
    }

    [Test]
    public async Task WhoeverHasNoMailLeft_IsToldToWait()
    {
        World world = new(mails: 0);

        var invited = await world.InviteAsync();
        World another = new(mails: 0);
        var invitation = another.Business.Invite(Juana, Martin, isOwner: false, BusinessBuilder.Now).Value;
        var sent = await another.SendAgainAsync(invitation.Id);

        await Assert.That(invited.Error.Code).IsEqualTo("businesses.owner_invitation.too_soon");
        await Assert.That(sent.Error.Code).IsEqualTo("businesses.owner_invitation.too_soon");
    }

    private sealed class World(int mails) : IIdentityFacade, IInvitationAllowance, IOncePerRun
    {
        private readonly BusinessId _id = BusinessId.New();
        private readonly Dictionary<string, object?> _done = new(StringComparer.Ordinal);
        private readonly FakeBusinesses _businesses = new();
        private int _left = mails;

        public Business Business
        {
            get
            {
                if (_businesses.Added.Count is 0)
                    RollBack();

                return _businesses.Added.Single();
            }
        }

        private TestPrincipal Caller =>
            new(
                PrincipalKind.User,
                Juana.Value.ToString("D"),
                new(_id.Value),
                new HashSet<string>(StringComparer.Ordinal)
            );

        /// <summary>The business is as it was before anybody asked.</summary>
        public void RollBack()
        {
            _businesses.Added.Clear();
            _businesses.Added.Add(Business.Create(_id, Juana, BusinessBuilder.Now));
        }

        public ValueTask<Result<SentInvitation>> InviteAsync()
        {
            _ = Business;
            InviteOwnerHandler handler = new(
                _businesses,
                this,
                this,
                this,
                Caller,
                new FakeTimeProvider(BusinessBuilder.Now)
            );
            return handler.Handle(new(Martin), CancellationToken.None);
        }

        public ValueTask<Result<SentInvitation>> SendAgainAsync(OwnerInvitationId id)
        {
            SendInvitationAgainHandler handler = new(
                _businesses,
                this,
                this,
                Caller,
                new FakeTimeProvider(BusinessBuilder.Now)
            );
            return handler.Handle(new(id), CancellationToken.None);
        }

        public Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken) =>
            Task.FromResult<TimeSpan?>(_left-- > 0 ? null : TimeSpan.FromMinutes(1));

        public async ValueTask<T> RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            if (!_done.TryGetValue(name, out var before))
                _done[name] = before = await work(cancellationToken);

            return (T)before!;
        }

        public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
            IReadOnlyList<Guid> personIds,
            CancellationToken cancellationToken
        ) => ValueTask.FromResult(Result.Of<IReadOnlyList<IdentityPerson>>([]));

        public ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
            Guid personId,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();
    }
}
