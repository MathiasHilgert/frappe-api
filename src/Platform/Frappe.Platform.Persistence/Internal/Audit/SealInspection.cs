using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Personal;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Compares what a seal says with what is there, and forgives what may be missing.</summary>
/// <param name="run">The seal.</param>
/// <param name="sealedAt">When it was made.</param>
/// <param name="boundaries">The seals before it that say when what it covers was written, the last first.</param>
/// <param name="ended">The periods that may be missing whole.</param>
/// <param name="absences">What else may be missing.</param>
/// <param name="protector">Reads what is personal.</param>
internal sealed class SealInspection(
    long run,
    DateTimeOffset sealedAt,
    IReadOnlyList<SealBoundary> boundaries,
    EndedPeriods ended,
    AuditAbsences absences,
    PersonalDataProtector protector
)
{
    /// <summary>What repeats waits two days at most to be told, and is the one that waits the longest.</summary>
    public static readonly TimeSpan Late = TimeSpan.FromDays(3);

    /// <summary>How far the clocks of two hosts may be from each other.</summary>
    public static readonly TimeSpan Early = TimeSpan.FromHours(1);

    /// <summary>How many problems of one seal are told apart: whoever changes a month is told of it with fewer.</summary>
    private const int Most = 20;

    /// <summary>
    /// How much later than an erasure an entry it emptied may say it is of: the clock of the host that wrote it may be ahead.
    /// </summary>
    private static readonly TimeSpan Ahead = TimeSpan.FromMinutes(1);

    private readonly List<AuditSealProblem> _problems = [];
    private readonly HashSet<ActorReference> _erased = [];

    /// <summary>What was wrong with the entries that were looked at.</summary>
    public IReadOnlyList<AuditSealProblem> Problems => _problems;

    /// <summary>Whoever was erased, and explains that something is not there.</summary>
    public IReadOnlyCollection<ActorReference> Erased => _erased;

    /// <summary>Whether each stretch is as it was sealed.</summary>
    public IEnumerable<AuditSealProblem> Compare(IReadOnlyList<SealPart> isSealed, IReadOnlyList<SealPart> found)
    {
        var places = isSealed.Concat(found).Select(part => (part.Stream, part.Month)).Distinct();
        foreach (var place in places)
        {
            var before = isSealed.FirstOrDefault(part => (part.Stream, part.Month) == place);
            var now = found.FirstOrDefault(part => (part.Stream, part.Month) == place);
            // A month goes whole. While anything of it is there, all of it is.
            if (before == now || (now is null && IsOver(place.Stream, place.Month)))
                continue;

            yield return Difference(place.Stream, place.Month, before?.Entries ?? 0, now?.Entries ?? 0);
        }
    }

    /// <summary>Whether what no digest covers of an entry is as it was: its day, whose its origin is and what is personal.</summary>
    public void Look(SealedEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var after = boundaries.FirstOrDefault(boundary => boundary.Next <= entry.Position)?.At;
        if (entry.At < after - Late || entry.At > sealedAt + Early)
            Tell(AuditSealProblemKind.Dated, $"{entry.Id} says a day it was not written in.");

        if (!entry.IsOriginOfItsTenant)
            Tell(AuditSealProblemKind.Content, $"Where {entry.Id} was done from is of another tenant.");

        foreach (var (column, stored, salt, proof) in entry.Personal)
        {
            if (KindOf(entry, column, stored, salt, proof) is { } kind)
                Tell(kind, $"{column} of {entry.Id}");
        }

        foreach (var (ordinal, isEmpty, isProved) in entry.Contents)
        {
            if (isEmpty ? !IsErased(TenantOf(entry), entry) : !isProved)
            {
                Tell(
                    isEmpty ? AuditSealProblemKind.Emptied : AuditSealProblemKind.Content,
                    $"What {entry.Id} is about, the number {ordinal}."
                );
            }
        }
    }

    private static bool Proves(byte[] proof, byte[]? salt, string text) =>
        salt is not null
        && CryptographicOperations.FixedTimeEquals(SHA256.HashData([.. salt, .. Encoding.UTF8.GetBytes(text)]), proof);

    private static ActorReference[] TenantOf(SealedEntry entry) =>
        entry.TenantId is { } tenant ? [ActorReference.OfTenant(new(tenant))] : [];

    private AuditSealProblem Difference(string stream, DateOnly month, long before, long now)
    {
        var where = $"{stream} {month:yyyy-MM}";
        if (before == now)
            return new(run, AuditSealProblemKind.Content, $"{where}: an entry says something else.");

        return new(run, AuditSealProblemKind.Count, $"{where}: {before} entries were sealed, and there are {now}.");
    }

    private AuditSealProblemKind? KindOf(SealedEntry entry, string column, string? stored, byte[]? salt, byte[]? proof)
    {
        if (stored is null)
            return proof is null || IsGone(entry, column) ? null : AuditSealProblemKind.Emptied;

        // It has a text nobody proved: it was not there when it was written.
        if (proof is null)
            return AuditSealProblemKind.Personal;

        var table = column is "address" or "device" ? AuditSchema.Origins : AuditSchema.Entries;
        try
        {
            var text = protector.Unprotect(
                entry.TenantId ?? PersonalDataProtector.NoTenant,
                new($"{PlatformSchema.Name}.{table}", column, entry.Id.ToString("D")),
                stored
            );
            return Proves(proof, salt, text) ? null : AuditSealProblemKind.Personal;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return AuditSealProblemKind.Unreadable;
        }
    }

    private void Tell(AuditSealProblemKind kind, string detail)
    {
        if (_problems.Count < Most)
            _problems.Add(new(run, kind, detail));
        else if (_problems.Count == Most)
            _problems.Add(new(run, kind, $"There are more in this seal than the {Most} that are told."));
    }

    /// <summary>Whether it may not be there: its period ended, or whose it was is erased.</summary>
    private bool IsGone(SealedEntry entry, string column)
    {
        if (column is "address" && ended.Holds(AuditBranch.Address, entry.At))
            return true;

        if (column is "device" && ended.Holds(AuditBranch.Device, entry.At))
            return true;

        // A try on an account by nobody known is emptied with the person who has the account.
        var isTry =
            column is "address" or "device"
            && entry.Stream is AuditEntry.AccessStream
            && entry.ActorType is Actor.AnonymousType;
        ActorReference[] owners =
        [
            new(entry.ActorType, entry.ActorId),
            .. isTry
                ? entry
                    .TargetIds.Where(id => Guid.TryParseExact(id, "D", out _))
                    .Select(id => new ActorReference(Actor.PersonType, id))
                : [],
            // Who of the platform came in, and why, outlives the tenant.
            .. entry.ActorType is Actor.OperatorType ? [] : TenantOf(entry),
        ];
        return IsErased(owners, entry);
    }

    /// <summary>Whether one of them was erased after the entry.</summary>
    private bool IsErased(ActorReference[] owners, SealedEntry entry)
    {
        var erased = Array.Find(owners, one =>
            absences.Erased.TryGetValue(one, out var until) && entry.At <= until + Ahead
        );
        if (erased is null)
            return false;

        _erased.Add(erased);
        return true;
    }

    private bool IsOver(string stream, DateOnly month) =>
        ended.Holds(
            stream is AuditEntry.AccessStream ? AuditBranch.Access : AuditBranch.Activity,
            new(month, TimeOnly.MinValue, TimeSpan.Zero)
        );
}
