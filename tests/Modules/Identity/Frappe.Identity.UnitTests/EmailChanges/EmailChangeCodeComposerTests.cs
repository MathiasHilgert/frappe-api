using Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Identity.UnitTests.Codes;
using Frappe.Platform.Application.Abstractions.Notifications;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.EmailChanges;

/// <summary>The mail of a change may wait in a queue, while somebody spends the tries of its code.</summary>
public sealed class EmailChangeCodeComposerTests
{
    [Test]
    [Arguments(0, 14, false, true)]
    [Arguments(4, 14, false, true)]
    [Arguments(5, 14, false, false)]
    [Arguments(0, 15, false, false)]
    [Arguments(0, 14, true, false)]
    public async Task CodeThatWouldBeRefused_IsNotSent(int tries, int minutes, bool waits, bool mailed)
    {
        World world = new();

        await Assert.That(await ComposeAsync(world, tries, minutes, waits) is not null).IsEqualTo(mailed);
    }

    [Test]
    [Arguments(0, 14, false, true)]
    [Arguments(5, 14, false, true)]
    [Arguments(0, 14, true, true)]
    [Arguments(0, 15, false, false)]
    public async Task OwnerOfATakenAddress_IsTold_WhateverBecameOfTheCode_UntilItExpires(
        int tries,
        int minutes,
        bool waits,
        bool told
    )
    {
        World world = new() { Owner = Subject.Register(Fixtures.Registration(), Fixtures.Noon) };

        var mail = await ComposeAsync(world, tries, minutes, waits);

        await Assert.That(mail is not null).IsEqualTo(told);
        if (mail is not null)
            await Assert.That(mail.Subject.Any(char.IsAsciiDigit)).IsFalse();
    }

    [Test]
    public async Task WhoeverHasJustMovedToTheAddress_IsNotToldOfThemselves()
    {
        World world = new();
        world.Owner = world.Subject;

        await Assert.That(await ComposeAsync(world, tries: 0, minutes: 1, waits: false)).IsNull();
    }

    private static async Task<Notification?> ComposeAsync(World world, int tries, int minutes, bool waits)
    {
        var counted = Enumerable
            .Range(0, tries)
            .Count(_ => world.Change.CountTry(Guid.NewGuid(), Fixtures.Noon).IsSuccess);
        await Assert.That(counted).IsEqualTo(tries);

        var composed = await new EmailChangeCodeComposer(
            world,
            world,
            new KeyedCodes(World.Options),
            new WaitingAddress(waits),
            new ConsoleLinks(Fixtures.Console),
            new FakeTimeProvider(Fixtures.Noon.AddMinutes(minutes))
        ).ComposeAsync(new(world.Change.Id.Value), CancellationToken.None);
        return composed.Value;
    }

    private sealed class World : IEmailChangeRepository, ISubjectRepository
    {
        public static readonly IOptions<IdentityOptions> Options = Microsoft.Extensions.Options.Options.Create(
            new IdentityOptions { CodeKey = Convert.ToBase64String(new byte[32]) }
        );

        public World() =>
            Change = EmailChange.Request(
                EmailChangeId.New(),
                Subject.Id,
                Email.Create("martina.new@example.com").Value,
                Fixtures.Noon
            );

        public Subject Subject { get; } = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        public EmailChange Change { get; }

        /// <summary>Who has the address that is asked for, when somebody does.</summary>
        public Subject? Owner { get; set; }

        public Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken) =>
            Task.FromResult<EmailChange?>(Change);

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            Task.FromResult<Subject?>(Subject);

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            Task.FromResult(Owner);

        public Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmailChange?> FindByPreviousAsync(
            Email previous,
            DateTimeOffset after,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public void Add(EmailChange change) => throw new NotSupportedException();

        public Task<EmailChange?> GetHeldAsync(
            SubjectId subject,
            EmailChangeId id,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task RemovePendingAsync(SubjectId subject, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemovePendingAsync(SubjectId subject, EmailChangeId kept, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Subject subject) => throw new NotSupportedException();
    }
}
