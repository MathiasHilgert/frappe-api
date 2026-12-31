using System.Collections.Concurrent;
using Frappe.Identity.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests;

/// <summary>The accounts of the platform, as Identity would tell them.</summary>
internal sealed class KnownPeople : IIdentityFacade
{
    private readonly ConcurrentDictionary<Guid, IdentityPerson> _people = new();

    /// <summary>Somebody with an account. Their address is good for one test.</summary>
    public IdentityPerson Register(string givenName, string familyName, string language)
    {
        var id = Guid.CreateVersion7();
        return _people[id] = new(id, givenName, familyName, $"{id:N}@example.com", language);
    }

    public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
        IReadOnlyList<Guid> personIds,
        CancellationToken cancellationToken
    ) =>
        ValueTask.FromResult(
            Result.Of<IReadOnlyList<IdentityPerson>>([
                .. personIds.Select(id => _people.GetValueOrDefault(id)).OfType<IdentityPerson>(),
            ])
        );

    public ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
        Guid personId,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();
}
