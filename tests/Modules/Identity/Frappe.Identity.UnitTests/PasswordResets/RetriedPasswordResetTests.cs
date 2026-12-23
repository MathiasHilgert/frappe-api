using Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;
using Frappe.Identity.Application.PasswordResets.RequestPasswordReset;
using Frappe.Identity.Application.PasswordResets.SendPasswordResetCode;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.PasswordResets;

/// <summary>The platform runs a request twice when it loses the connection. The address has one code left.</summary>
public sealed class RetriedPasswordResetTests
{
    [Test]
    public async Task ResetWhoseCommitLanded_IsAnsweredAgain_AndNotMadeAgain()
    {
        World world = new();
        RequestPasswordResetHandler handler = new(world, world, world, world, world.Time);

        var lost = await handler.Handle(new(Fixtures.Martina.Email), CancellationToken.None);
        var answered = await handler.Handle(new(Fixtures.Martina.Email), CancellationToken.None);

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(world.Kept.Count).IsEqualTo(1);
    }

    [Test]
    public async Task CodeWhoseCommitLanded_IsAnsweredAgain_AndNotToldToWait()
    {
        World world = new();
        SendPasswordResetCodeHandler handler = new(world, world, world, world, world.Time);
        var reset = PasswordReset.Request(PasswordResetId.New(), Fixtures.Martina.Email, Fixtures.Noon);
        world.Add(reset);
        world.Time.Advance(TimeSpan.FromMinutes(2));

        var lost = await handler.Handle(new(reset.Id), CancellationToken.None);
        var answered = await handler.Handle(new(reset.Id), CancellationToken.None);

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(reset.DomainEvents.Count).IsEqualTo(2);
    }

    private sealed class World : IPasswordResetRepository, ICodeAllowance, IOncePerRun, IAfterCommit
    {
        private readonly Dictionary<string, object?> _done = new(StringComparer.Ordinal);
        private int _codesLeft = 1;

        public FakeTimeProvider Time { get; } = new(Fixtures.Noon);

        public List<PasswordReset> Kept { get; } = [];

        public Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            Task.FromResult(Kept.SingleOrDefault(one => one.Id == id));

        public Task<PasswordReset?> GetHeldAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            GetAsync(id, cancellationToken);

        public Task<ResetTarget?> FindTargetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task CloseOthersAsync(
            Email address,
            PasswordResetId used,
            DateTimeOffset now,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public void Add(PasswordReset reset) => Kept.Add(reset);

        public Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken) =>
            Task.FromResult<TimeSpan?>(_codesLeft-- > 0 ? null : TimeSpan.FromMinutes(1));

        public async ValueTask<T> RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            ArgumentNullException.ThrowIfNull(work);
            if (!_done.TryGetValue(name, out var before))
                _done[name] = before = await work(cancellationToken);

            return (T)before!;
        }

        public void Run(Action action) { }

        public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
