using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.UnitTests.Codes;

public sealed class CodeFailuresTests
{
    private static readonly Email Ana = Email.Create("ana@example.com").Value;

    [Test]
    public async Task Mailbox_HasTwentyFailuresADay_HoweverItIsWritten_AndTheStoreDoesNotLearnIt()
    {
        Store store = new();
        CodeFailures failures = new(store, store);

        await failures.CountAsync(Ana, CancellationToken.None);
        await failures.CountAsync(Email.Create("ana+shop@example.com").Value, CancellationToken.None);
        await failures.ForgetAsync(Ana, CancellationToken.None);

        await Assert.That(store.Names.Distinct(StringComparer.Ordinal)).IsEquivalentTo(store.Forgotten);
        await Assert.That(store.Names[0]).DoesNotContain(Ana.Value);
        await Assert
            .That(store.Asked.Select(window => $"{window.Limit} in {window.Length} {window.Slides}"))
            .IsEquivalentTo(["20 in 1.00:00:00 True"]);
    }

    [Test]
    public async Task Wait_IsAskedForTheSameMailbox_AndCountsNothing()
    {
        Store store = new();
        CodeFailures failures = new(store, store);
        var before = await failures.WaitAsync(Ana, CancellationToken.None);
        await failures.CountAsync(Ana, CancellationToken.None);

        var after = await failures.WaitAsync(Email.Create("ana+shop@example.com").Value, CancellationToken.None);

        await Assert.That(before).IsNull();
        await Assert.That(after).IsEqualTo(TimeSpan.FromHours(3));
        await Assert.That(store.Names.Count).IsEqualTo(1);
    }

    private sealed class Store : ISharedWindows, IPersonalLookup
    {
        public List<string> Names { get; } = [];

        public List<string> Forgotten { get; } = [];

        public IReadOnlyList<SharedWindow> Asked { get; private set; } = [];

        public ValueTask<WindowAnswer?> TakeAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        )
        {
            Names.Add(name);
            Asked = windows;
            return ValueTask.FromResult<WindowAnswer?>(new(IsTaken: true, TimeSpan.Zero));
        }

        public ValueTask<TimeSpan?> WaitAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        ) => ValueTask.FromResult<TimeSpan?>(Names.Contains(name) ? TimeSpan.FromHours(3) : null);

        public ValueTask ForgetAsync(
            string name,
            IReadOnlyList<SharedWindow> windows,
            CancellationToken cancellationToken
        )
        {
            Forgotten.Add(name);
            return ValueTask.CompletedTask;
        }

        public byte[] Hash(string value) => throw new NotSupportedException();

        public byte[] HashInNoTenant(string value) =>
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
    }
}
