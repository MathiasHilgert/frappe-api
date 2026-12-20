using Frappe.Geo.Application.Addresses;

namespace Frappe.Geo.Application.Ports;

/// <summary>
/// A service that suggests addresses and turns a suggestion into an address. A country names the ones it uses, in
/// order, in configuration; nothing else tells one from another.
/// </summary>
internal interface IAddressProvider
{
    /// <summary>The name configuration and a suggestion's id know it by.</summary>
    string Name { get; }

    /// <summary>Whether it has what it needs to be called: a provider that needs a key and has none is skipped.</summary>
    bool IsReady { get; }

    /// <summary>The most calls of one operation in a day, for the whole platform; none when it is not capped.</summary>
    int? DailyCap { get; }

    /// <summary>The credit its terms ask to show next to what it answers, if any.</summary>
    string? Attribution { get; }

    /// <summary>
    /// Whether a reference has the shape of the ones it gives. One that does not was made up by the caller: it is
    /// answered as unknown with no call.
    /// </summary>
    bool Gives(string reference);

    Task<ProviderAnswer<IReadOnlyList<ProviderSuggestion>>> SuggestAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    );

    /// <summary>The address of a suggestion it gave: the search carries the suggestion's reference as its text.</summary>
    Task<ProviderAnswer<ProviderAddress>> ResolveAsync(AddressSearch search, CancellationToken cancellationToken);
}
