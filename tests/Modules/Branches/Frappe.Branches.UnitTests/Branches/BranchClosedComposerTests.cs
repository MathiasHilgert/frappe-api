using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Branches.MailBranchClosed;
using Frappe.Branches.Application.Branches.MailBranchEnded;
using Frappe.Branches.Application.Branches.MailLastDayTakenBack;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Schedules;
using Frappe.Businesses.Contracts;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>A mail may leave long after what it tells: it tells that, and nothing that was decided later.</summary>
public sealed class BranchClosedComposerTests
{
    private static readonly DateOnly January = new(2027, 1, 18);
    private static readonly DateOnly February = new(2027, 2, 7);

    private readonly Branch _branch = InService();
    private readonly Guid _reader = Guid.CreateVersion7();

    [Test]
    public async Task LastDay_IsTold_WhileItIsTheOneTheyChose()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));

        await Assert.That((await ComposeAsync(January))!.Subject).IsEqualTo("Palermo cierra el 18 de enero de 2027");
    }

    [Test]
    public async Task LastDay_IsNotTold_OnceSomebodyChoseAnother_OrTookItBack_OrClosedItBefore()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));
        Must(_branch.SetLastDay(February, new("sold"), Today, Now.AddMinutes(1)));
        await Assert.That(await ComposeAsync(January)).IsNull();

        Must(_branch.TakeBackLastDay(Today, Now.AddMinutes(2)));
        await Assert.That(await ComposeAsync(February, Now.AddMinutes(1))).IsNull();

        Must(_branch.Close(new("sold"), Today, Now.AddMinutes(3)));
        await Assert.That(await ComposeAsync(February, Now.AddMinutes(1))).IsNull();
    }

    /// <summary>The job wrote down that it ended: what they chose is still what happened.</summary>
    [Test]
    public async Task LastDay_IsTold_AlsoOnceItEnded()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));
        _branch.Settle(January.AddDays(1), Now.AddDays(15));

        await Assert.That((await ComposeAsync(January))!.Subject).IsEqualTo("Palermo cierra el 18 de enero de 2027");
    }

    [Test]
    public async Task Closure_IsTold_UnlessItWasOpenedAgain_AndClosedByAnother()
    {
        Must(_branch.Close(new("sold"), Today, Now));

        await Assert.That((await ComposeAsync(lastDay: null))!.Subject).IsEqualTo("Palermo se cerró para siempre");
        await Assert.That(await ComposeAsync(lastDay: null, Now.AddHours(-1))).IsNull();
    }

    /// <summary>Whoever opened it again by the time it leaves knows, and it is not closed.</summary>
    [Test]
    public async Task EndOfTheLastDay_IsTold_UnlessItWasOpenedAgain()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));
        _branch.Settle(January.AddDays(1), Now.AddDays(15));

        await Assert.That((await ComposeEndedAsync())!.Subject).IsEqualTo("Palermo ya cerró para siempre");

        Must(_branch.Reopen(name: null, Now.AddDays(16)));
        await Assert.That(await ComposeEndedAsync()).IsNull();
    }

    /// <summary>It goes on, unless somebody chose another last day or closed it by the time it leaves.</summary>
    [Test]
    public async Task LastDayTakenBack_IsTold_WhileTheBranchGoesOn()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now.AddMinutes(-1)));
        Must(_branch.TakeBackLastDay(Today, Now));
        await Assert
            .That((await ComposeTakenBackAsync())!.Subject)
            .IsEqualTo("Palermo ya no cierra el 18 de enero de 2027");

        Must(_branch.SetLastDay(February, new("sold"), Today, Now.AddMinutes(1)));
        await Assert.That(await ComposeTakenBackAsync()).IsNull();

        Must(_branch.Close(new("sold"), Today, Now.AddMinutes(2)));
        await Assert.That(await ComposeTakenBackAsync()).IsNull();
    }

    /// <summary>The same day, chosen again by somebody else, has a mail of its own.</summary>
    [Test]
    public async Task LastDay_IsToldOnce_WhenItIsTakenBackAndChosenAgain()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));
        Must(_branch.TakeBackLastDay(Today, Now.AddMinutes(1)));
        Must(_branch.SetLastDay(January, new("sold"), Today, Now.AddMinutes(2)));

        await Assert.That(await ComposeAsync(January)).IsNull();
        await Assert.That(await ComposeAsync(January, Now.AddMinutes(2))).IsNotNull();
    }

    /// <summary>Another reason for the same day is for nobody else, and what was told stands.</summary>
    [Test]
    public async Task LastDay_IsStillTold_WhenOnlyItsReasonChanged()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));
        Must(_branch.SetLastDay(January, new("moved_out"), Today, Now.AddMinutes(1)));

        await Assert.That(await ComposeAsync(January)).IsNotNull();
    }

    /// <summary>It does not go on as always: it was closed, and is being prepared again.</summary>
    [Test]
    public async Task LastDayTakenBack_IsNotTold_OnceItWasClosedAndOpenedAgain()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now.AddMinutes(-1)));
        Must(_branch.TakeBackLastDay(Today, Now));
        Must(_branch.Close(new("sold"), Today, Now.AddMinutes(1)));
        Must(_branch.Reopen(name: null, Now.AddMinutes(2)));

        await Assert.That(await ComposeTakenBackAsync()).IsNull();
    }

    /// <summary>
    /// They were an owner when it was sent, and what it says is of a business that is not theirs any more.
    /// </summary>
    [Test]
    public async Task WhoeverIsNoOwnerAnyMore_IsToldNothing()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));

        var composed = await ComposeForAsync(Result.Of<IReadOnlyList<Guid>>([Guid.CreateVersion7()]));

        await Assert.That(composed.IsSuccess).IsTrue();
        await Assert.That(composed.Value).IsNull();
    }

    /// <summary>Nobody knows whether they still are, so it is tried again and not forgotten.</summary>
    [Test]
    public async Task OwnersThatCannotBeRead_AreAskedAgain()
    {
        Must(_branch.SetLastDay(January, new("sold"), Today, Now));

        var composed = await ComposeForAsync(Error.Conflict("branches.test.down", "Nobody answers."));

        await Assert.That(composed.IsFailure).IsTrue();
    }

    private async Task<Result<Notification?>> ComposeForAsync(Result<IReadOnlyList<Guid>> owners)
    {
        World world = new(_branch, owners);
        BranchClosedComposer composer = new(new(world, world, world, world, null!), world, world);
        return await composer.ComposeAsync(
            new(_branch.Id.Value, _reader, _reader, January, Now),
            CancellationToken.None
        );
    }

    private async Task<Notification?> ComposeEndedAsync()
    {
        World world = new(_branch, Result.Of<IReadOnlyList<Guid>>([_reader]));
        BranchEndedComposer composer = new(new(world, world, world, world, null!), world, world);
        return Must(
            await composer.ComposeAsync(
                new(_branch.Id.Value, _reader, January, Now.AddDays(15)),
                CancellationToken.None
            )
        );
    }

    private async Task<Notification?> ComposeTakenBackAsync()
    {
        World world = new(_branch, Result.Of<IReadOnlyList<Guid>>([_reader]));
        LastDayTakenBackComposer composer = new(new(world, world, world, world, null!), world, world);
        return Must(
            await composer.ComposeAsync(
                new(_branch.Id.Value, _reader, Guid.CreateVersion7(), January, Now),
                CancellationToken.None
            )
        );
    }

    private async Task<Notification?> ComposeAsync(DateOnly? lastDay, DateTimeOffset? decidedAt = null)
    {
        World world = new(_branch, Result.Of<IReadOnlyList<Guid>>([_reader]));
        BranchClosedComposer composer = new(new(world, world, world, world, null!), world, world);
        return Must(
            await composer.ComposeAsync(
                new(_branch.Id.Value, _reader, Guid.CreateVersion7(), lastDay, decidedAt ?? Now),
                CancellationToken.None
            )
        );
    }

    /// <summary>The branch as it is by then, and a business and people who are always there.</summary>
    /// <param name="branch">The branch.</param>
    /// <param name="owners">Who owns the business.</param>
    private sealed class World(Branch branch, Result<IReadOnlyList<Guid>> owners)
        : IBranchReader,
            IBusinessesFacade,
            IIdentityFacade,
            ICurrentPrincipal,
            IConsoleLinks
    {
        public PrincipalKind Kind => PrincipalKind.System;

        public Actor Actor => throw new NotSupportedException();

        public string? SubjectId => null;

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;

        public TenantId? TenantId { get; } = new(Guid.CreateVersion7());

        public string Support => "support@example.com";

        public Uri Branch(Guid business, BranchId branch) => new("https://console.test/");

        public Task<BranchRoom> RoomAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<WholeBranch>> ListInServiceAsync(
            DateTimeOffset now,
            BranchId? after,
            int take,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<WholeBranch?> FindWholeAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<BranchProfile?> FindProfileAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<StoredBranch?> FindAsync(BranchId id, CancellationToken cancellationToken) =>
            Task.FromResult<StoredBranch?>(new(branch, Schedule.Of(branch.Id, BuenosAires, Now), HasStops: false));

        public ValueTask<Result<BusinessFacts>> GetAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<Result<BusinessFacts>>(
                new BusinessFacts(
                    IsActive: true,
                    "La Esquina",
                    "es",
                    [],
                    Description: null,
                    new(null, null, null, null, null, null, null, null)
                )
            );

        public ValueTask<Result<ReadOnlyMemory<byte>?>> GetMailLogoAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Of<ReadOnlyMemory<byte>?>(null));

        public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
            IReadOnlyList<Guid> personIds,
            CancellationToken cancellationToken
        ) =>
            ValueTask.FromResult(
                Result.Of<IReadOnlyList<IdentityPerson>>([
                    .. personIds.Select(id => new IdentityPerson(id, "Juana", null, "juana@example.com", "es")),
                ])
            );

        public Task<IReadOnlyList<StoredBranch>> FindAsync(
            IReadOnlyCollection<BranchId> ids,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<TypedBranch?> FindBranchAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<StoredBranch>> ListWorkingAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<TypedBranch>> FindBranchesAsync(
            IReadOnlyCollection<BranchId> ids,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<WholeBranch>> ListAsync(
            bool areClosedForGood,
            DateTimeOffset now,
            BranchId? after,
            int take,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask<Result<IReadOnlyList<Guid>>> ListOwnersAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(owners);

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
