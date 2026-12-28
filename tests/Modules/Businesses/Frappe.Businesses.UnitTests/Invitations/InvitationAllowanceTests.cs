using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure.Invitations;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Businesses.UnitTests.Invitations;

public sealed class InvitationAllowanceTests
{
    private static readonly PersonId Juana = new(Guid.Parse("01a2bb14-0000-7000-8000-000000000001"));

    [Test]
    public async Task Person_WritesToAnAddressOnceAMinute_AndFiveTimesADay_AndAHundredInAll_WithoutTheStoreLearningIt()
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        var wait = await TakeAsync(store, "ana@example.com");

        await Assert.That(wait).IsNull();
        await Assert
            .That(store.Asked)
            .IsEquivalentTo([
                "businesses:invitations:01a2bb14000070008000000000000001:0102 1 in 00:00:58 True",
                "businesses:invitations:01a2bb14000070008000000000000001:0102 5 in 1.00:00:00 True",
                "businesses:invitations:01a2bb14000070008000000000000001 100 in 1.00:00:00 True",
            ]);
    }

    [Test]
    public async Task WhoeverWroteTooMuch_IsToldHowLongToWait() =>
        await Assert
            .That(await TakeAsync(new(new WindowAnswer(IsTaken: false, TimeSpan.FromHours(3))), "ana@example.com"))
            .IsEqualTo(TimeSpan.FromHours(3));

    [Test]
    [Arguments("ana+shop@example.com", "ana@example.com")]
    [Arguments("a.na@gmail.com", "ana@gmail.com")]
    public async Task Address_IsCountedAsItsMailbox(string typed, string counted)
    {
        Store store = new(new WindowAnswer(IsTaken: true, TimeSpan.Zero));

        await TakeAsync(store, typed);

        await Assert.That(store.Hashed).IsEqualTo(counted);
    }

    /// <summary>What was not sent does not take from the ones of the day.</summary>
    [Test]
    public async Task InvitationThatHasToWait_IsNotCountedInAll()
    {
        Store store = new(new WindowAnswer(IsTaken: false, TimeSpan.FromMinutes(1)));

        await TakeAsync(store, "ana@example.com");

        await Assert.That(store.Asked).Count().IsEqualTo(2);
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
        public string? Hashed { get; private set; }

        public List<string> Asked { get; } = [];

        public ValueTask<WindowAnswer?> TakeAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        )
        {
            Asked.AddRange(windows.Select(window => $"{name} {window.Limit} in {window.Length} {window.Slides}"));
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
