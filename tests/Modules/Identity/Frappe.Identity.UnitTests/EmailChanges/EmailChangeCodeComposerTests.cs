using Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.EmailChanges;

/// <summary>The mail of a change may wait in a queue, while its owner recovers the account.</summary>
public sealed class EmailChangeCodeComposerTests
{
    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task ChangeAskedForBeforeEverySessionEnded_SendsNoCode(bool ended, bool mailed)
    {
        World world = new();
        if (ended)
            world.Subject.ChangePassword(new("$argon2id$hers"), Fixtures.Noon.AddMinutes(2));

        var composed = await new EmailChangeCodeComposer(
            world,
            world,
            new KeyedCodes(World.Options),
            new ConsoleLinks(World.Options),
            new FakeTimeProvider(Fixtures.Noon.AddMinutes(3))
        ).ComposeAsync(new(world.Change.Id.Value), CancellationToken.None);

        await Assert.That(composed.Value is not null).IsEqualTo(mailed);
    }

    private sealed class World : IEmailChangeRepository, ISubjectRepository
    {
        public static readonly IOptions<IdentityOptions> Options = Microsoft.Extensions.Options.Options.Create(
            new IdentityOptions
            {
                CodeKey = Convert.ToBase64String(new byte[32]),
                Console = new Uri("https://console.frappe.test/"),
            }
        );

        public World() =>
            Change = EmailChange.Request(
                EmailChangeId.New(),
                Subject.Id,
                Email.Create("martina.new@example.com").Value,
                Fixtures.Noon.AddMinutes(1)
            );

        public Subject Subject { get; } = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        public EmailChange Change { get; }

        public Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken) =>
            Task.FromResult<EmailChange?>(Change);

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            Task.FromResult<Subject?>(Subject);

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            Task.FromResult<Subject?>(null);

        public Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmailChange?> FindByPreviousAsync(
            Email previous,
            DateTimeOffset after,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public void Add(EmailChange change) => throw new NotSupportedException();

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
