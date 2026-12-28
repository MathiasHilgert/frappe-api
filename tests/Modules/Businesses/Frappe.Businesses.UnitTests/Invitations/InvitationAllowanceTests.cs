using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure.Invitations;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Businesses.UnitTests.Invitations;

public sealed class InvitationAllowanceTests
{
    private static readonly PersonId Juana = new(Guid.Parse("01a2bb14-0000-7000-8000-000000000001"));

    [Test]
    public async Task Person_WritesToAnAddressOnceAMinute_AndFiveTimesADay_WithoutTheStoreLearningIt()
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        var wait = await TakeAsync(store, "ana@example.com");

        await Assert.That(wait).IsNull();
        await Assert.That(store.Name).IsEqualTo("businesses:invitations:01a2bb14000070008000000000000001:0102");
        await Assert
            .That(store.Asked.Select(window => $"{window.Limit} in {window.Length} {window.Slides}"))
            .IsEquivalentTo(["1 in 00:00:58 True", "5 in 1.00:00:00 True"]);
    }

    [Test]
    public async Task WhoeverWroteTooMuch_IsToldHowLongToWait() =>
        await Assert
            .That(await TakeAsync(new(new WindowAnswer(IsTaken: false, TimeSpan.FromHours(3))), "ana@example.com"))
            .IsEqualTo(TimeSpan.FromHours(3));

    [Test]
    [Arguments("ana+shop@example.com", "ana@example.com")]
    [Arguments("+ana@example.com", "+ana@example.com")]
    [Arguments("ana@example.com", "ana@example.com")]
    public async Task AddressWithATag_IsCountedAsItsMailbox(string typed, string counted)
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        await TakeAsync(store, typed);

        await Assert.That(store.Hashed).IsEqualTo(counted);
    }

    [Test]
    public async Task StoreThatDoesNotAnswer_StopsNobody() =>
        await Assert.That(await TakeAsync(new(answer: null), "ana@example.com")).IsNull();

    private static Task<TimeSpan?> TakeAsync(Store store, string address) =>
        new InvitationAllowance(store, store).TakeAsync(
            Juana,
            InvitedEmail.Create(address).Value,
            CancellationToken.None
        );

    private sealed class Store(WindowAnswer? answer) : ISharedWindows, IPersonalLookup
    {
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

        public byte[] Hash(string value) => throw new NotSupportedException();

        public byte[] HashInNoTenant(string value)
        {
            Hashed = value;
            return [1, 2];
        }
    }
}
