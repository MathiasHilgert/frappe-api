using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The first ones of the same are written whole, and the rest of the window is one entry that says how many. PostgreSQL
/// knows that there is a rest and what it is about; Valkey only how many, so a rest that is lost is still told.
/// </summary>
internal sealed partial class AuditRepetitions(
    ISharedWindows windows,
    ISharedCounters counters,
    IAuditTallies tallies,
    PersonalDataProtector protector,
    IOptions<AuditRepetitionOptions> options,
    ILogger<AuditRepetitions> logger
)
{
    /// <summary>
    /// How long after its window a tally still waits. A replica whose clock is late adds to it until then, and what is
    /// told once is told whole.
    /// </summary>
    internal static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a tally and its count are kept. Whoever tells them may be down for a while, and not for ever.
    /// </summary>
    internal static readonly TimeSpan Kept = TimeSpan.FromDays(2);

    private volatile OpenOnes _open = new(0);

    /// <summary>
    /// Counts it in place of writing it. <see langword="false"/> when it is to be written: it is one of the first, or
    /// nobody can count. One that was counted and whose answer was lost is written too: nobody can tell it from one that was
    /// not, and the audit rather says one twice than none.
    /// </summary>
    public async ValueTask<bool> CountAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var name = NameOf(entry);
        SharedWindow window = new(settings.First, settings.Window, Slides: false);
        if (await windows.TakeAsync(name, [window], cancellationToken) is not { IsTaken: false })
            return false;

        // As the window itself counts: from the start of the clock of Unix, by its length.
        var length = (long)settings.Window.TotalMilliseconds;
        var end = ((entry.At.ToUnixTimeMilliseconds() / length) + 1) * length;
        var id = Hash($"{name}\n{end}");
        var known = OpenIn(end).Ids;
        var isOpen = known.ContainsKey(id) || await tallies.IsOpenAsync(id, cancellationToken);
        if (await counters.AddAsync(id, Kept, cancellationToken) is not { } count)
            return false;

        // Somebody had counted one before this one, and the store forgot it.
        if (isOpen && count == 1)
        {
            AuditTelemetry.Lost(entry.Kind);
            Log.Forgotten(logger, entry.Kind);
        }

        // Whatever the number is: whoever was given the first may have ended before writing it down, or never have heard.
        if (!isOpen)
            await OpenAsync(entry, id, end, cancellationToken);

        known.TryAdd(id, 0);
        AuditTelemetry.Repeated(entry.Kind);
        return true;
    }

    /// <summary>
    /// The entry that tells a tally, and whether how many was lost. It throws when no key of this host reads it, and gives
    /// nothing while Valkey does not answer: it may still have the count.
    /// </summary>
    public async ValueTask<(AuditEntry Entry, bool IsLost)?> ReadAsync(
        AuditTally tally,
        CancellationToken cancellationToken
    )
    {
        if (await counters.ReadAsync(tally.Id, cancellationToken) is not { } count)
            return null;

        var note = protector.Unprotect(PersonalDataProtector.NoTenant, PlaceOf(tally.Kind, tally.Id), tally.Note);
        var entry = JsonSerializer.Deserialize<AuditEntry>(note)! with
        {
            At = tally.DueAt - Grace,
            // It is there because of one, however many the store forgot.
            Repeated = (int)Math.Clamp(count, 1, int.MaxValue),
        };
        return (entry, IsLost: count == 0);
    }

    /// <summary>Forgets how many there were, once that is told.</summary>
    public async ValueTask ForgetAsync(AuditTally tally, CancellationToken cancellationToken) =>
        await counters.ForgetAsync(tally.Id, cancellationToken);

    /// <summary>
    /// Empties what waits to be told of what is personal of an actor. One no key of this host reads may name them: it is left
    /// as it is, and whoever erases has to know. It goes by itself in two days, told or not.
    /// </summary>
    /// <returns>Whether every one was read.</returns>
    public async Task<bool> EraseAsync(ActorReference actor, CancellationToken cancellationToken)
    {
        var isWhole = true;
        foreach (
            var tally in await tallies.ListDueAsync(
                DateTimeOffset.MaxValue,
                after: null,
                int.MaxValue,
                cancellationToken
            )
        )
        {
            try
            {
                if (WithoutWhatIsOf(actor, tally) is { } note)
                    await tallies.RewriteAsync(tally, note, cancellationToken);
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
            {
                Log.NotErased(logger, exception, tally.Kind);
                isWhole = false;
            }
        }

        return isWhole;
    }

    /// <summary>They did it, or nobody known tried it on what is theirs: where that was from is of them, more likely than not.</summary>
    private static bool IsOf(AuditEntry entry, ActorReference actor) =>
        entry.Actor.Reference == actor
        || (entry.TenantId is { } tenant && ActorReference.OfTenant(tenant) == actor)
        || (
            entry.Actor.Type is Actor.AnonymousType
            && actor.Type is Actor.PersonType
            // Only an id that is of one thing in the world says that both are the same.
            && Guid.TryParse(actor.Id, out _)
            && entry.Targets.Any(target => string.Equals(target.Id, actor.Id, StringComparison.Ordinal))
        );

    /// <summary>
    /// The tenant somebody made up. It does not tell two apart, or a new one each time would be a new entry each time; and
    /// a summary does not say it, or it would blame one tenant for what was asked of many.
    /// </summary>
    private static bool IsNotClaimed(AuditTarget target) =>
        !string.Equals(target.Type, AuditWriter.NamedTenantType, StringComparison.Ordinal);

    private static PersonalLocation PlaceOf(string kind, string id) =>
        new($"{PlatformSchema.Name}.{PlatformSchema.AuditTallies}", $"note.{kind}", id);

    /// <summary>The note of a tally with nothing personal of the actor; none when it is not of them.</summary>
    private string? WithoutWhatIsOf(ActorReference actor, AuditTally tally)
    {
        var place = PlaceOf(tally.Kind, tally.Id);
        var note = protector.Unprotect(PersonalDataProtector.NoTenant, place, tally.Note);
        var entry = JsonSerializer.Deserialize<AuditEntry>(note)!;
        if (!IsOf(entry, actor))
            return null;

        var emptied = entry with { Actor = entry.Actor with { Name = null }, Reason = null, Source = null };
        return protector.Protect(PersonalDataProtector.NoTenant, place, JsonSerializer.Serialize(emptied));
    }

    /// <summary>Writes down that there is a rest, with what tells it.</summary>
    private Task OpenAsync(AuditEntry entry, string id, long end, CancellationToken cancellationToken)
    {
        var note = JsonSerializer.Serialize(entry with { Targets = [.. entry.Targets.Where(IsNotClaimed)] });
        var secret = protector.Protect(PersonalDataProtector.NoTenant, PlaceOf(entry.Kind, id), note);
        var due = DateTimeOffset.FromUnixTimeMilliseconds(end) + Grace;
        return tallies.OpenAsync(new(id, entry.Kind, secret, due), cancellationToken);
    }

    /// <summary>The ones this process knows are written down in the window that ends then.</summary>
    private OpenOnes OpenIn(long end)
    {
        var open = _open;
        // One that comes late, after the next window started, asks the database.
        if (open.End < end)
            _open = open = new(end);

        return open.End == end ? open : new(end);
    }

    /// <summary>
    /// What makes two of them the same: who, what, about what and from where. Where it came from counts for somebody known
    /// too: their session may be in the hands of somebody else.
    /// </summary>
    private string NameOf(AuditEntry entry) =>
        Hash(
            string.Join(
                '\n',
                [
                    entry.TenantId?.ToString(),
                    entry.Actor.Type,
                    entry.Actor.Id,
                    entry.Source?.Address,
                    entry.Action,
                    entry.Kind,
                    entry.Result,
                    .. entry.Targets.Where(IsNotClaimed).Select(target => $"{target.Type}:{target.Id}"),
                ]
            )
        );

    /// <summary>With a key: there are few enough addresses to try them all.</summary>
    private string Hash(string name) =>
        Convert.ToHexStringLower(protector.Hash(PersonalDataProtector.NoTenant, $"audit\n{name}"));

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The shared counters forgot how many times an entry of {Kind} was repeated: the audit will say less."
        )]
        public static partial void Forgotten(ILogger logger, string kind);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "An entry of {Kind} that waits to be told cannot be read with any configured key, so nobody knows whether it names whoever was erased."
        )]
        public static partial void NotErased(ILogger logger, Exception exception, string kind);
    }

    private sealed class OpenOnes(long end)
    {
        public long End { get; } = end;

        public ConcurrentDictionary<string, byte> Ids { get; } = new(StringComparer.Ordinal);
    }
}
