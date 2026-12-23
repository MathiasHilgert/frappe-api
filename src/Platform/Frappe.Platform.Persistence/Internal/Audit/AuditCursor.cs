using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Personal;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Where a page of the audit goes on from. Reading a list is recorded once and not for each of its pages, so a cursor
/// carries a proof that its list was asked for: whoever made one up would read it all and leave nothing.
/// </summary>
/// <param name="After">The place of the last entry of the page before.</param>
/// <param name="Since">When the list was asked for.</param>
internal sealed record AuditCursor(AuditPlace After, DateTimeOffset Since)
{
    private const int IdSize = 16;
    private const int SinceAt = IdSize + sizeof(long);
    private const int BodySize = SinceAt + sizeof(long);
    private const int ProofSize = 16;

    /// <summary>How long the pages of a list are one reading. After it the next page is another one, and is recorded.</summary>
    private static readonly TimeSpan OneReading = TimeSpan.FromHours(1);

    /// <summary>Reads one. It gives nothing for one that is not of this tenant, this person and this filter.</summary>
    public static AuditCursor? Open(
        string text,
        TenantId tenant,
        ActorReference who,
        AuditLogFilter filter,
        PersonalDataProtector protector
    )
    {
        Span<byte> bytes = stackalloc byte[BodySize + ProofSize];
        if (
            text.Length != Base64Url.GetEncodedLength(bytes.Length)
            || Base64Url.DecodeFromChars(text, bytes, out _, out var written) != OperationStatus.Done
            || written != bytes.Length
        )
            return null;

        var body = bytes[..BodySize];
        if (!CryptographicOperations.FixedTimeEquals(ProofOf(body, tenant, who, filter, protector), bytes[BodySize..]))
            return null;

        return new(new(MomentAt(body[IdSize..]), new(body[..IdSize], bigEndian: true)), MomentAt(body[SinceAt..]));
    }

    /// <summary>Whether a page asked for now is still of the reading that was recorded.</summary>
    public bool IsOfOneReading(DateTimeOffset now) => now - Since < OneReading;

    public string Close(TenantId tenant, ActorReference who, AuditLogFilter filter, PersonalDataProtector protector)
    {
        Span<byte> bytes = stackalloc byte[BodySize + ProofSize];
        var body = bytes[..BodySize];
        After.Id.TryWriteBytes(body, bigEndian: true, out _);
        BinaryPrimitives.WriteInt64BigEndian(body[IdSize..], After.At.UtcTicks);
        BinaryPrimitives.WriteInt64BigEndian(body[SinceAt..], Since.UtcTicks);
        ProofOf(body, tenant, who, filter, protector).CopyTo(bytes[BodySize..]);
        return Base64Url.EncodeToString(bytes);
    }

    // Read once it is known to be one of ours, so it is a moment some calendar has.
    private static DateTimeOffset MomentAt(ReadOnlySpan<byte> bytes) =>
        new(BinaryPrimitives.ReadInt64BigEndian(bytes), TimeSpan.Zero);

    private static ReadOnlySpan<byte> ProofOf(
        ReadOnlySpan<byte> body,
        TenantId tenant,
        ActorReference who,
        AuditLogFilter filter,
        PersonalDataProtector protector
    )
    {
        var whose = JsonSerializer.Serialize(new { Who = who, Filter = filter });
        return protector.Hash(tenant.Value, $"audit.cursor\n{Convert.ToHexString(body)}\n{whose}").AsSpan(0, ProofSize);
    }
}
