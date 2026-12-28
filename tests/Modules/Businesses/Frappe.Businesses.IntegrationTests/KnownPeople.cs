using System.Collections.Concurrent;
using Frappe.Identity.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>The accounts of the platform, as Identity would tell them.</summary>
internal sealed class KnownPeople : IIdentityFacade
{
    private readonly ConcurrentDictionary<Guid, IdentityPerson> _people = new();
    private readonly ConcurrentDictionary<Guid, AccountTakeover> _takeovers = new();

    public static string NewAddress() => $"{Guid.CreateVersion7():N}@example.com";

    /// <summary>Somebody with an account. Their address is good for one test.</summary>
    public IdentityPerson Register(
        string givenName,
        string? familyName = null,
        string? email = null,
        string language = "es"
    )
    {
        IdentityPerson person = new(Guid.CreateVersion7(), givenName, familyName, email ?? NewAddress(), language);
        _people[person.Id] = person;
        return person;
    }

    /// <summary>Somebody else had their account between the two moments.</summary>
    public void Steal(IdentityPerson person, DateTimeOffset takenAt, DateTimeOffset givenBackAt) =>
        _takeovers[person.Id] = new(takenAt, givenBackAt);

    /// <summary>They have it no more, or it cannot be read.</summary>
    public void Forget(IdentityPerson person) => _people.TryRemove(person.Id, out _);

    public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
        IReadOnlyList<Guid> personIds,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<IdentityPerson> found =
        [
            .. personIds.Select(id => _people.GetValueOrDefault(id)).OfType<IdentityPerson>(),
        ];
        return ValueTask.FromResult(Result.Of(found));
    }

    public ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Of(Find(email) is not null));

    public ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Of(Find(email)?.Language));

    public ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
        Guid personId,
        CancellationToken cancellationToken
    ) =>
        ValueTask.FromResult(
            Result.Of<IReadOnlyList<AccountTakeover>>(
                _takeovers.TryGetValue(personId, out var takeover) ? [takeover] : []
            )
        );

    private IdentityPerson? Find(string email) =>
        _people.Values.FirstOrDefault(person => string.Equals(person.Email, email, StringComparison.OrdinalIgnoreCase));
}
