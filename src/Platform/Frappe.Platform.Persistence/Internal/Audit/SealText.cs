using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What a seal says. Its names and their order are what is signed: another version writes another number.</summary>
internal sealed record SealText
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public int Version { get; init; } = CurrentVersion;

    public required long Run { get; init; }

    /// <summary>Said by the first seal since somebody started again, which covers all there was; none in any other.</summary>
    public required SealRestart? StartedAgain { get; init; }

    /// <summary>
    /// Which database counts these transactions, as PostgreSQL identifies it. A dump that is restored is in another one, and
    /// the same numbers are of other transactions there.
    /// </summary>
    public required string Database { get; init; }

    /// <summary>The first transaction it covers.</summary>
    public required ulong From { get; init; }

    /// <summary>The first transaction it does not cover.</summary>
    public required ulong To { get; init; }

    /// <summary>
    /// The next transaction there would be. What has this one or a later one was written after this seal, whenever it says.
    /// </summary>
    public required ulong Next { get; init; }

    public required DateTimeOffset SealedAt { get; init; }

    /// <summary>
    /// Everything written before this moment is in this seal or in one before; none while nobody can say. It is behind
    /// <see cref="SealedAt"/> for as long as a transaction stays open.
    /// </summary>
    public required DateTimeOffset? Reaches { get; init; }

    /// <summary>The signature of the seal before; none for the first.</summary>
    public required string? Previous { get; init; }

    /// <summary>
    /// What is before this may be gone, by what is kept: it was over by the setting of some day. It only goes forward, so a
    /// setting that is made longer brings nothing back.
    /// </summary>
    public required IReadOnlyDictionary<AuditBranch, DateTimeOffset> KeptSince { get; init; }

    /// <summary>What there was, by stream and month: a month ends whole, and what is left can still be checked.</summary>
    public required IReadOnlyList<SealPart> Parts { get; init; }

    public static SealText? Read(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<SealText>(text, Json) is { Version: CurrentVersion } seal ? seal : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string Write() => JsonSerializer.Serialize(this, Json);
}
