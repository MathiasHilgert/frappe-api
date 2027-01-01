using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Registrations.ConfirmRegistration;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.UnitTests.Codes;

public sealed class CodeTriesTests
{
    private static readonly OneTimeCode Sent = OneTimeCode.Create("123456").Value;
    private static readonly OneTimeCode Wrong = OneTimeCode.Create("654321").Value;

    private readonly World _world = new();

    [Test]
    public async Task RightCode_GivesTheTry_WhichWasCommittedBeforeItWasCompared()
    {
        var tried = await TakeAsync(Sent);

        await Assert.That(tried.Value).IsEqualTo(_world.Counted.Value);
        await Assert.That(string.Join(',', _world.Done)).IsEqualTo("count,commit,code 3");
    }

    [Test]
    public async Task WrongCode_IsRejected_AndItsTryStaysCounted()
    {
        var tried = await TakeAsync(Wrong);

        await Assert.That(tried.Error).IsEqualTo(CodeErrors.Rejected);
        await Assert.That(_world.Done).Contains("commit");
    }

    [Test]
    public async Task TryThatIsNotGiven_IsRefusedAsItWas_AndNothingIsCompared()
    {
        _world.Counted = CodeErrors.TooManyFailures(TimeSpan.FromMinutes(5));

        var tried = await TakeAsync(Sent);

        await Assert.That(tried.Error.Code).IsEqualTo(CodeErrors.TooManyCode);
        await Assert.That(string.Join(',', _world.Done)).IsEqualTo("count");
    }

    /// <summary>The platform runs the request again when it loses the database: whoever typed it once pays for one.</summary>
    [Test]
    public async Task RequestThatRunsAgain_IsCountedOnce()
    {
        var first = await TakeAsync(Wrong);
        var again = await TakeAsync(Wrong);

        await Assert.That(first.Error).IsEqualTo(CodeErrors.Rejected);
        await Assert.That(again.Error).IsEqualTo(CodeErrors.Rejected);
        await Assert.That(_world.Done.Count(step => step is "count")).IsEqualTo(1);
        await Assert
            .That(_world.Names.Distinct(StringComparer.Ordinal).Single())
            .IsEqualTo(nameof(CountRegistrationTry));
    }

    private ValueTask<Result<CountedTry>> TakeAsync(OneTimeCode typed)
    {
        RegistrationId id = new(Guid.CreateVersion7());
        return _world.Tries.TakeAsync(
            _world,
            new CountRegistrationTry(id),
            typed,
            (codes, number) => codes.Of(id, number),
            CancellationToken.None
        );
    }

    /// <summary>It writes down what is done, in order.</summary>
    private sealed class World
        : IUnitOfWorkScope,
            IOncePerRun,
            ICodes,
            ICommandHandler<CountRegistrationTry, Result<CountedTry>>
    {
        private readonly Dictionary<string, object?> _given = new(StringComparer.Ordinal);

        public World() => Tries = new(this, this, this);

        public CodeTries Tries { get; }

        public List<string> Done { get; } = [];

        public List<string> Names { get; } = [];

        public Result<CountedTry> Counted { get; set; } = new CountedTry(3, Email.Create("ana@example.com").Value);

        public ValueTask<Result<CountedTry>> Handle(CountRegistrationTry command, CancellationToken cancellationToken)
        {
            Done.Add("count");
            return ValueTask.FromResult(Counted);
        }

        async ValueTask<T> IUnitOfWorkScope.RunAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            bool writesInbox,
            CancellationToken cancellationToken
        )
        {
            var result = await work(cancellationToken);
            if (result.IsSuccess)
                Done.Add("commit");

            return result;
        }

        async ValueTask<T> IOncePerRun.RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            Names.Add(name);
            if (!_given.TryGetValue(name, out var before))
                _given[name] = before = await work(cancellationToken);

            return (T)before!;
        }

        public OneTimeCode Of(RegistrationId registration, int number)
        {
            Done.Add($"code {number}");
            return Sent;
        }

        public OneTimeCode Of(PasswordResetId reset, int number) => throw new NotSupportedException();

        public OneTimeCode Of(EmailChangeId change, int number) => throw new NotSupportedException();
    }
}
