using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What a handler adds to the entry the audit writes by itself. Nobody has to: every change is recorded without it.
/// </summary>
public interface IAuditNote
{
    /// <summary>
    /// Why it is done, as somebody wrote it. It is kept encrypted, since it may name a person, and the last one given is
    /// the one that stays.
    /// </summary>
    void Because(string reason);

    /// <summary>
    /// What it is about, when nothing of it changes: what a delicate read shows, or the account somebody failed to enter.
    /// </summary>
    /// <typeparam name="TAggregate">The kind of thing.</typeparam>
    /// <param name="id">Which one, as its column has it.</param>
    void About<TAggregate>(string id)
        where TAggregate : IAggregateRoot;

    /// <summary>What it is about, when that is no aggregate: an entry of the audit itself.</summary>
    /// <param name="kind">The kind of thing, in PascalCase as the name of an aggregate would be: <c>Entry</c>.</param>
    /// <param name="id">Which one.</param>
    void About(string kind, string id);

    /// <summary>
    /// That a delicate read goes on from another the audit has: the next page of the same list. It leaves no entry of its
    /// own, so whoever says it has checked it, and not because the caller said so.
    /// </summary>
    void FollowsARead();

    /// <summary>
    /// That a change is also a way to come in, from here on: a failure is recorded as one of somebody who tried to. What
    /// goes well is a change like any other. A command that does nothing but let somebody in says so with
    /// <see cref="AuditKind.Session"/>.
    /// </summary>
    void TriesToComeIn();

    /// <summary>
    /// Who somebody that came with no session turned out to be, once they proved it. What they do from there is theirs in
    /// the audit, and nothing is authorized with it. It says nothing of whoever came with a session.
    /// </summary>
    void ProvedToBe(Actor actor);
}
