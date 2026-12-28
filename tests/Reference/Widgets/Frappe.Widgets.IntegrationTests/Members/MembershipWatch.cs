using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests.Members;

/// <summary>What the platform asked about each person, and what a test wants answered instead.</summary>
internal sealed class MembershipWatch
{
    private readonly ConcurrentDictionary<string, int> _asked = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<(string Person, Membership? Membership)> _decided = new();
    private readonly ConcurrentDictionary<string, Queue<Exception>> _failures = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Membership?> _found = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _expelled = new(StringComparer.Ordinal);

    /// <summary>From now on they are no member of anything, whatever their session says.</summary>
    public void Expel(string person) => _expelled[person] = true;

    /// <summary>The next times it is asked who they are, this happens instead.</summary>
    public void FailNext(string person, params Exception[] failures) => _failures[person] = new(failures);

    public int TimesAsked(string person) => _asked.GetValueOrDefault(person);

    public Membership? FoundOf(string person) => _found.GetValueOrDefault(person);

    /// <summary>What each decision about them was made with.</summary>
    public IReadOnlyList<Membership?> DecidedWith(string person) =>
        [
            .. _decided
                .Where(one => string.Equals(one.Person, person, StringComparison.Ordinal))
                .Select(one => one.Membership),
        ];

    public void Asked(string person)
    {
        _asked.AddOrUpdate(person, 1, (_, times) => times + 1);
        if (_failures.TryGetValue(person, out var failures) && failures.TryDequeue(out var failure))
            throw failure;
    }

    public Membership? Answer(string person, Membership? membership) =>
        _found[person] = _expelled.ContainsKey(person) ? null : membership;

    public void Decided(string person, Membership? membership) => _decided.Enqueue((person, membership));
}
