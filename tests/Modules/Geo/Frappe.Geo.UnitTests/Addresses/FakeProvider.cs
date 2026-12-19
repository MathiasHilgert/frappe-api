using Frappe.Geo.Application.Addresses;
using Frappe.Geo.Application.Ports;

namespace Frappe.Geo.UnitTests.Addresses;

/// <summary>A provider that answers what a test tells it to, and counts how often it was asked.</summary>
internal sealed class FakeProvider(string name) : IAddressProvider
{
    public string Name => name;

    public bool IsReady { get; init; } = true;

    public int? DailyCap { get; init; }

    public string? Attribution => $"by {name}";

    public ProviderOutcome Outcome { get; init; } = ProviderOutcome.Answered;

    public IReadOnlyList<ProviderSuggestion> Suggestions { get; init; } =
    [new("ref", "Street 1, Town", "Street 1", "Town")];

    public int Asked { get; private set; }

    public AddressSearch? Last { get; private set; }

    /// <summary>A reference that starts with "forged" is one this provider never gave.</summary>
    public bool Gives(string reference) => !reference.StartsWith("forged", StringComparison.Ordinal);

    public Task<ProviderAnswer<IReadOnlyList<ProviderSuggestion>>> SuggestAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    )
    {
        Asked++;
        Last = search;
        return Task.FromResult(new ProviderAnswer<IReadOnlyList<ProviderSuggestion>>(Outcome, Answered(Suggestions)));
    }

    public Task<ProviderAnswer<ProviderAddress>> ResolveAsync(AddressSearch search, CancellationToken cancellationToken)
    {
        Asked++;
        Last = search;
        ProviderAddress address = new("Street 1, Town", "Street", "1", null, -1.5, 2.5, "0001", "Town", "Region");
        return Task.FromResult(new ProviderAnswer<ProviderAddress>(Outcome, Answered(address)));
    }

    private T? Answered<T>(T value)
        where T : class => Outcome == ProviderOutcome.Answered ? value : null;
}
