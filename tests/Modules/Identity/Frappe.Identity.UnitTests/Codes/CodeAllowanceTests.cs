using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.UnitTests.Codes;

public sealed class CodeAllowanceTests
{
    private static readonly Email Ana = Email.Create("ana@example.com").Value;

    [Test]
    public async Task Address_HasOneCodeAMinute_AndFiveAnHour_WithoutTheStoreLearningIt()
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        var wait = await new CodeAllowance(store, store, store).TakeAsync(Ana, CancellationToken.None);

        await Assert.That(wait).IsNull();
        await Assert.That(store.Name).IsEqualTo("identity:codes:0102");
        await Assert.That(store.Hashed).IsEqualTo("ana@example.com");
        await Assert
            .That(store.Asked.Select(window => $"{window.Limit} in {window.Length} {window.Slides}"))
            .IsEquivalentTo(["1 in 00:00:58 True", "5 in 01:00:00 True"]);
    }

    [Test]
    public async Task SixthCodeOfAnHour_Waits()
    {
        Store store = new(new WindowAnswer(IsTaken: false, TimeSpan.FromMinutes(20)));

        var wait = await new CodeAllowance(store, store, store).TakeAsync(Ana, CancellationToken.None);

        await Assert.That(wait).IsEqualTo(TimeSpan.FromMinutes(20));
    }

    [Test]
    [Arguments("ana+shop@example.com", "ana@example.com")]
    [Arguments("+ana@example.com", "+ana@example.com")]
    [Arguments("ana@example.com", "ana@example.com")]
    public async Task AddressWithATag_IsCountedAsItsMailbox(string typed, string counted)
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        await new CodeAllowance(store, store, store).TakeAsync(Email.Create(typed).Value, CancellationToken.None);

        await Assert.That(store.Hashed).IsEqualTo(counted);
    }

    [Test]
    public async Task AddressThatWaitsForItsWrongCodes_IsSentNone_AndSpendsNothing()
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero)) { Wrong = TimeSpan.FromHours(3) };

        var wait = await new CodeAllowance(store, store, store).TakeAsync(Ana, CancellationToken.None);

        await Assert.That(wait).IsEqualTo(TimeSpan.FromHours(3));
        await Assert.That(store.Asked).IsEmpty();
    }

    [Test]
    public async Task StoreThatDoesNotAnswer_StopsNobody()
    {
        Store store = new(answer: null);

        await Assert.That(await new CodeAllowance(store, store, store).TakeAsync(Ana, CancellationToken.None)).IsNull();
    }

    private sealed class Store(WindowAnswer? answer) : ISharedWindows, IPersonalLookup, ICodeFailures
    {
        public TimeSpan? Wrong { get; init; }

        public string? Name { get; private set; }

        public string? Hashed { get; private set; }

        public IReadOnlyList<SharedWindow> Asked { get; private set; } = [];

        public ValueTask<WindowAnswer?> TakeAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        )
        {
            (Name, Asked) = (name, windows);
            return ValueTask.FromResult(answer);
        }

        public ValueTask<TimeSpan?> WaitAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask ForgetAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<TimeSpan?> WaitAsync(Email address, CancellationToken cancellationToken) => Task.FromResult(Wrong);

        public Task<TimeSpan?> CountAsync(Email address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ForgetAsync(Email address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public byte[] Hash(string value) => throw new NotSupportedException();

        public byte[] HashInNoTenant(string value)
        {
            Hashed = value;
            return [1, 2];
        }
    }
}
