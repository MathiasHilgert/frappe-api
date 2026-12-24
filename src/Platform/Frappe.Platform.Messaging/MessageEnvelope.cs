using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Tenancy = Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Messaging;

/// <summary>
/// The metadata of a message, carried in headers as CloudEvents attributes in binary mode. The body holds only
/// the payload.
/// </summary>
public sealed record MessageEnvelope
{
    public const string SpecVersion = "1.0";

    public required string Id { get; init; }

    /// <summary>The publishing module, as <c>frappe.&lt;module&gt;</c>.</summary>
    public required string Source { get; init; }

    /// <summary>The message's contract name with its version, which is also its subject.</summary>
    public required string Type { get; init; }

    public required DateTimeOffset Time { get; init; }

    /// <summary>The tenant the message belongs to; none only for a message whose contract is global.</summary>
    public TenantId? TenantId { get; init; }

    public required string CorrelationId { get; init; }

    /// <summary>The id of the message whose handling sent this one.</summary>
    public string? CausationId { get; init; }

    public string? TraceParent { get; init; }

    public string? AggregateId { get; init; }

    public long? AggregateVersion { get; init; }

    /// <summary>The deadline of an asynchronous command.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>When a scheduled message is due; a moment already past means at once.</summary>
    public DateTimeOffset? DeliverAt { get; init; }

    /// <summary>The language of whoever caused the message; none when a schedule did.</summary>
    public Locale? Locale { get; init; }

    /// <summary>
    /// Who started the chain of work this message belongs to, by id and never by name; none when a schedule did, or
    /// nobody that is known. It is there to be written down: a subscriber decides nothing with it.
    /// </summary>
    public ActorReference? Initiator { get; init; }

    /// <summary>Reads an envelope from headers, or names the required attribute that is missing or malformed.</summary>
    /// <param name="headers">The headers of the message.</param>
    /// <param name="isGlobal">
    /// Whether the contract of the message is global. A global message must carry no tenant, and any other must
    /// carry one: the contract decides, never the message. The language of a global message is left out.
    /// </param>
    /// <param name="envelope">The envelope, when the headers hold one.</param>
    /// <param name="missing">The attribute that is missing, malformed or, for the tenant of a global message, present.</param>
    public static bool TryRead(
        IReadOnlyDictionary<string, string> headers,
        bool isGlobal,
        [NotNullWhen(true)] out MessageEnvelope? envelope,
        [NotNullWhen(false)] out string? missing
    )
    {
        ArgumentNullException.ThrowIfNull(headers);
        envelope = null;
        missing = MessageHeaders.Required.FirstOrDefault(name =>
            string.IsNullOrWhiteSpace(headers.GetValueOrDefault(name))
        );
        if (missing is not null)
            return false;

        TenantId? tenant = null;
        if (!TryTime(headers[MessageHeaders.Time], out var time))
            missing = MessageHeaders.Time;
        else if (!TryTenant(headers.GetValueOrDefault(MessageHeaders.TenantId), isGlobal, out tenant))
            missing = MessageHeaders.TenantId;
        else
        {
            envelope = new MessageEnvelope
            {
                Id = headers[MessageHeaders.Id],
                Source = headers[MessageHeaders.Source],
                Type = headers[MessageHeaders.Type],
                Time = time,
                TenantId = tenant,
                CorrelationId = headers[MessageHeaders.CorrelationId],
                CausationId = headers.GetValueOrDefault(MessageHeaders.CausationId),
                TraceParent = headers.GetValueOrDefault(MessageHeaders.TraceParent),
                AggregateId = headers.GetValueOrDefault(MessageHeaders.AggregateId),
                AggregateVersion = long.TryParse(
                    headers.GetValueOrDefault(MessageHeaders.AggregateVersion),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var version
                )
                    ? version
                    : null,
                ExpiresAt = TryTime(headers.GetValueOrDefault(MessageHeaders.ExpiresAt), out var expiresAt)
                    ? expiresAt
                    : null,
                DeliverAt = TryTime(headers.GetValueOrDefault(MessageHeaders.DeliverAt), out var deliverAt)
                    ? deliverAt
                    : null,
                // A global message is in nobody's language: one that names a language is read without it.
                Locale =
                    !isGlobal && Locale.TryCreate(headers.GetValueOrDefault(MessageHeaders.Locale), out var locale)
                        ? locale
                        : null,
                Initiator = headers.GetValueOrDefault(MessageHeaders.InitiatorType) is { Length: > 0 } type
                    ? new(type, headers.GetValueOrDefault(MessageHeaders.InitiatorId))
                    : null,
            };
        }

        return envelope is not null;
    }

    /// <summary>The headers of this envelope. Optional attributes that have no value are left out.</summary>
    public IReadOnlyDictionary<string, string> ToHeaders()
    {
        Dictionary<string, string> headers = new(StringComparer.Ordinal)
        {
            [MessageHeaders.SpecVersion] = SpecVersion,
            [MessageHeaders.Id] = Id,
            [MessageHeaders.Source] = Source,
            [MessageHeaders.Type] = Type,
            [MessageHeaders.Time] = Format(Time),
            [MessageHeaders.CorrelationId] = CorrelationId,
        };
        Add(headers, MessageHeaders.TenantId, TenantId?.ToString());
        Add(headers, MessageHeaders.CausationId, CausationId);
        Add(headers, MessageHeaders.TraceParent, TraceParent);
        Add(headers, MessageHeaders.AggregateId, AggregateId);
        Add(headers, MessageHeaders.AggregateVersion, AggregateVersion?.ToString(CultureInfo.InvariantCulture));
        Add(headers, MessageHeaders.ExpiresAt, ExpiresAt is { } expiresAt ? Format(expiresAt) : null);
        Add(headers, MessageHeaders.DeliverAt, DeliverAt is { } deliverAt ? Format(deliverAt) : null);
        Add(headers, MessageHeaders.Locale, Locale?.Value);
        Add(headers, MessageHeaders.InitiatorType, Initiator?.Type);
        Add(headers, MessageHeaders.InitiatorId, Initiator?.Id);
        return headers;
    }

    /// <summary>A global message names no tenant at all; any other names exactly one.</summary>
    private static bool TryTenant(string? header, bool isGlobal, out TenantId? tenant)
    {
        tenant = null;
        if (isGlobal)
            return header is null;

        if (!Tenancy.TenantId.TryParse(header, CultureInfo.InvariantCulture, out var parsed))
            return false;

        tenant = parsed;
        return true;
    }

    private static void Add(Dictionary<string, string> headers, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
            headers[name] = value;
    }

    private static string Format(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static bool TryTime(string? value, out DateTimeOffset time) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out time);
}
