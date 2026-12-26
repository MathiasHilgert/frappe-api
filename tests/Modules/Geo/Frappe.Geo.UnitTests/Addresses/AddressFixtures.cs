using Frappe.Geo.Application.Addresses;
using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Application.Places;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.UnitTests.Addresses;

/// <summary>The desk of a country whose providers a test chooses, with the count of the day in memory.</summary>
internal sealed class AddressFixtures(params FakeProvider[] chain)
    : IAddressProviders,
        IAddressUsage,
        IUnitOfWorkScope,
        IAddressLocalities
{
    public static readonly CountryCode Zedland = new("ZZ");

    /// <summary>A country of the catalogue that names no provider.</summary>
    public static readonly CountryCode NoProviders = new("QQ");

    public Dictionary<(AddressOperation Operation, string Provider), int> Counts { get; private set; } = [];

    /// <summary>What the last address was looked up with.</summary>
    public (string? Code, string? Name, string? Region) Looked { get; private set; }

    /// <summary>The days the calls were counted in.</summary>
    public List<DateOnly> Days { get; } = [];

    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>What the commit of a count fails with, or nothing when it commits.</summary>
    public Error? CommitFailure { get; init; }

    /// <summary>The desk of one run: asked twice, it is a run that the platform started again.</summary>
    public AddressDesk Desk => new(this, this, this, new RememberedRun(), Time);

    public IReadOnlyList<IAddressProvider> For(CountryCode country) => country == Zedland ? chain : [];

    public Task<int?> ReserveAsync(
        DateOnly day,
        AddressOperation operation,
        string provider,
        int cap,
        CancellationToken cancellationToken
    )
    {
        Days.Add(day);
        var count = Counts.GetValueOrDefault((operation, provider));
        if (count >= cap)
            return Task.FromResult<int?>(null);

        Counts[(operation, provider)] = count + 1;
        return Task.FromResult<int?>(count + 1);
    }

    public async ValueTask<T> RunAsync<T>(
        Func<CancellationToken, ValueTask<T>> work,
        bool writesInbox,
        CancellationToken cancellationToken
    )
        where T : IOutcome<T>
    {
        ArgumentNullException.ThrowIfNull(work);
        Dictionary<(AddressOperation Operation, string Provider), int> before = new(Counts);
        var result = await work(cancellationToken);
        if (result.IsFailure || CommitFailure is not { } error)
            return result;

        // What did not commit was not counted.
        Counts = before;
        return T.Failure(error);
    }

    public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
        Task.FromResult(country == Zedland || country == NoProviders);

    public Task<LocalitySummary?> FindAsync(
        CountryCode country,
        string? code,
        string? name,
        string? region,
        CancellationToken cancellationToken
    )
    {
        Looked = (code, name, region);
        PlaceReference north = new($"{country.Value}-1", "North", new("region", "Region"));
        return Task.FromResult<LocalitySummary?>(
            new($"{country.Value}-{code}", "Port", north, [north], Government: null, PartOf: null)
        );
    }
}
