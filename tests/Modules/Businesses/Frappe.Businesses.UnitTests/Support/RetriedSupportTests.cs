using Frappe.Businesses.Application.Support.EraseBusiness;
using Frappe.Businesses.Application.Support.RecoverBusiness;
using Frappe.Businesses.Application.Support.ReinstateBusiness;
using Frappe.Businesses.Application.Support.SuspendBusiness;
using Frappe.Businesses.Application.Support.UndoTakeover;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Businesses.UnitTests.Support;

/// <summary>
/// The commit of a command lands and its answer is lost: the platform runs it again, and Eva is told what it did the first time.
/// </summary>
public sealed class RetriedSupportTests
{
    private static readonly DateTimeOffset Now = BusinessBuilder.Now;
    private static readonly PersonId Juana = new(Guid.CreateVersion7());
    private static readonly PersonId Thief = new(Guid.CreateVersion7());
    private static readonly PersonId Accomplice = new(Guid.CreateVersion7());
    private static readonly DateTimeOffset Later = Now.AddDays(10);

    [Test]
    [Arguments("suspend")]
    [Arguments("reinstate")]
    [Arguments("recover")]
    [Arguments("erase")]
    public async Task WhatWasDone_IsToldAsDone_AndDoneOnce(string command)
    {
        World world = new(command);
        var first = await world.RunAsync(command);
        var (told, mails) = (world.Told(), world.Mails);

        var again = await world.RunAsync(command);
        world.EndRun();
        var another = await world.RunAsync(command);

        await Assert.That((first.IsSuccess, again.IsSuccess, another.IsSuccess)).IsEqualTo((true, true, false));
        await Assert.That(told).IsNotEmpty();
        await Assert.That(world.Told()).IsEmpty();
        await Assert.That(world.Mails).IsEqualTo(mails);
    }

    [Test]
    public async Task TakeoversThatWereUndone_AreToldTheSameWay()
    {
        World world = new("undo");

        var first = await world.UndoAsync();
        var again = await world.UndoAsync();
        world.EndRun();
        var another = await world.UndoAsync();

        await Assert.That(first.Value.Out).IsEquivalentTo([Thief]);
        await Assert.That(again.Value).IsSameReferenceAs(first.Value);
        await Assert.That(another.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
    }

    /// <summary>Somebody had the account twice, and let somebody in each time.</summary>
    [Test]
    public async Task EveryTakeoverOfTheAccount_IsUndoneInOneRun()
    {
        World world = new("undo") { Takeovers = [new(Later, Later.AddDays(1)), new(Now, Now.AddDays(1))] };
        world.Join(Accomplice, Later);

        var undone = await world.UndoAsync();

        await Assert.That(undone.Value.Out).IsEquivalentTo([Accomplice, Thief]);
        await Assert.That(world.Business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([Juana]);
    }

    /// <summary>Until the account is given back nobody knows of the theft: support hears what to do first.</summary>
    [Test]
    public async Task AccountThatWasNotGivenBack_IsSaidToComeFirst()
    {
        World world = new("undo") { Takeovers = [] };

        var undone = await world.UndoAsync();

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(undone.Error.Message).Contains("give it back first");
    }

    [Test]
    public async Task ErasedBusiness_HasNoTakeoverToUndo_AndSaysWhy()
    {
        World world = new("erase");
        BusinessBuilder.Must(await world.RunAsync("erase"));

        await Assert.That((await world.UndoAsync()).Error.Code).IsEqualTo(BusinessErrors.ErasedCode);
    }

    private sealed class World : IIdentityFacade, IOncePerRun, ITenantErasures, IMessageSender
    {
        private readonly FakeBusinesses _businesses = new();
        private readonly FakeTimeProvider _time = new(Now.AddDays(40));
        private readonly Dictionary<string, object?> _said = new(StringComparer.Ordinal);

        public World(string command)
        {
            Business = Business.Create(BusinessId.New(), Juana, Now);
            _businesses.Added.Add(Business);
            if (command is "reinstate")
                BusinessBuilder.Must(Business.Suspend(SuspensionReason.Misuse, Now));

            if (command is "recover" or "erase")
                BusinessBuilder.Must(Business.Close(Juana, Now));

            if (command is "recover")
                Business.Settle(Now.AddDays(30));

            if (command is "undo")
                Join(Thief, Now);

            Told();
        }

        public Business Business { get; }

        /// <summary>The times that somebody else had the account, the last one first.</summary>
        public IReadOnlyList<AccountTakeover> Takeovers { get; init; } = [new(Now, Now.AddDays(1))];

        /// <summary>The mails that were asked for since the last time somebody looked.</summary>
        public int Mails { get; private set; }

        private TestPrincipal Caller =>
            new(PrincipalKind.System, "eva", new(Business.Id.Value), new HashSet<string>(StringComparer.Ordinal));

        public void Join(PersonId person, DateTimeOffset at)
        {
            var email = InvitedEmail.Create($"{person.Value:N}@example.com").Value;
            var invitation = Business.Invite(Juana, email, isOwner: false, at).Value;
            BusinessBuilder.Must(Business.Accept(invitation.Id, person, email, at));
        }

        public List<IDomainEvent> Told()
        {
            List<IDomainEvent> told = [.. ((IAggregateRoot)Business).DomainEvents];
            ((IAggregateRoot)Business).ClearDomainEvents();
            return told;
        }

        /// <summary>Whatever comes next, somebody typed again.</summary>
        public void EndRun() => _said.Clear();

        public ValueTask<Result> RunAsync(string command) =>
            command switch
            {
                "suspend" => new SuspendBusinessHandler(_businesses, this, this, Caller, _time).Handle(
                    new(SuspensionReason.Misuse),
                    CancellationToken.None
                ),
                "reinstate" => new ReinstateBusinessHandler(_businesses, this, this, Caller, _time).Handle(
                    new(),
                    CancellationToken.None
                ),
                "recover" => new RecoverBusinessHandler(_businesses, this, this, Caller, _time).Handle(
                    new(),
                    CancellationToken.None
                ),
                _ => new EraseBusinessHandler(_businesses, this, this, Caller, _time).Handle(
                    new(),
                    CancellationToken.None
                ),
            };

        public ValueTask<Result<TakeoverUndone>> UndoAsync() =>
            new UndoTakeoverHandler(_businesses, this, this, this, Caller, _time).Handle(
                new(Juana),
                CancellationToken.None
            );

        public async ValueTask<T> RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            if (!_said.TryGetValue(name, out var before))
                _said[name] = before = await work(cancellationToken);

            return (T)before!;
        }

        public void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
            where TMessage : class => Mails++;

        public void SendTo<TMessage>(TenantId tenant, TMessage message)
            where TMessage : class => throw new NotSupportedException();

        public Task AskAsync(TenantId tenant, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<TenantId>> ListDueAsync(string part, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AnswerAsync(TenantId tenant, string part, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<TenantErasure?> FindAsync(TenantId tenant, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
            Guid personId,
            CancellationToken cancellationToken
        ) => ValueTask.FromResult(Result.Of(Takeovers));

        public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
            IReadOnlyList<Guid> personIds,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
