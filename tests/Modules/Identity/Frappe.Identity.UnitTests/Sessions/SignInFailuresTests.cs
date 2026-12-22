using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Sessions;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.UnitTests.Sessions;

public sealed class SignInFailuresTests
{
    private static readonly Email Ana = Email.Create("ana@example.com").Value;
    private static readonly Origin Home = new("203.0.113.7");

    [Test]
    public async Task Failures_AreCountedByPlace_SoNobodyKeepsSomebodyElseOut()
    {
        Store store = new();
        SignInFailures failures = new(store, store);

        await failures.CountAsync(Ana, Home, CancellationToken.None);
        await failures.CountAsync(Ana, new("198.51.100.9"), CancellationToken.None);
        await failures.CountAsync(Email.Create("eva@example.com").Value, Home, CancellationToken.None);

        await Assert.That(store.Names.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(3);
        await Assert
            .That(store.Asked.Select(window => $"{window.Limit} in {window.Length} {window.Slides}"))
            .IsEquivalentTo(["10 in 00:15:00 True"]);
    }

    [Test]
    public async Task Store_LearnsNeitherTheAddressNorThePlace()
    {
        Store store = new();

        await new SignInFailures(store, store).CountAsync(Ana, Home, CancellationToken.None);

        await Assert.That(store.Names.Single()).DoesNotContain(Ana.Value);
        await Assert.That(store.Names.Single()).DoesNotContain(Home.Value);
    }

    [Test]
    public async Task GettingItRight_ForgetsWhatThatPlaceCounted()
    {
        Store store = new();
        SignInFailures failures = new(store, store);
        await failures.CountAsync(Ana, Home, CancellationToken.None);

        await failures.ForgetAsync(Ana, Home, CancellationToken.None);

        await Assert.That(store.Forgotten).IsEquivalentTo(store.Names);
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
        ) => throw new NotSupportedException();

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
