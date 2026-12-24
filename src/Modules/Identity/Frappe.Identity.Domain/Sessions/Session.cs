using System.Diagnostics.CodeAnalysis;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// That a subject proved who it is, on one device. It ends when it is not used for a while, and always some time after
/// it was opened.
/// </summary>
internal sealed class Session : AggregateRoot<SessionId>
{
    /// <summary>How long it lasts without use.</summary>
    public static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(7);

    /// <summary>How long it lasts, however much it is used.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private Session(
        SessionId id,
        SubjectId subjectId,
        SignInMethod method,
        byte[] tokenHash,
        DateTimeOffset openedAt,
        DateTimeOffset provenAt,
        DateTimeOffset lastUsedAt
    )
        : base(id)
    {
        SubjectId = subjectId;
        Method = method;
        TokenHash = tokenHash;
        OpenedAt = openedAt;
        ProvenAt = provenAt;
        LastUsedAt = lastUsedAt;
    }

    public SubjectId SubjectId { get; private set; }

    public SignInMethod Method { get; private set; }

    [Secret]
    [SuppressMessage(
        "Performance",
        "CA1819:Properties should not return arrays",
        Justification = "It is a column of bytes, compared by the database."
    )]
    public byte[] TokenHash { get; private set; }

    public DeviceName? Device { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    /// <summary>When whoever holds it last proved who they are.</summary>
    public DateTimeOffset ProvenAt { get; private set; }

    [NotAudited("It moves while the session is used, and says nothing that anybody did.")]
    public DateTimeOffset LastUsedAt { get; private set; }

    public DateTimeOffset AbsoluteExpiresAt => OpenedAt + Lifetime;

    public DateTimeOffset IdleExpiresAt =>
        LastUsedAt + IdleLifetime < AbsoluteExpiresAt ? LastUsedAt + IdleLifetime : AbsoluteExpiresAt;

    /// <summary>The oldest moment a session may have been used last, and opened, to still count.</summary>
    public static (DateTimeOffset UsedAfter, DateTimeOffset OpenedAfter) LiveAt(DateTimeOffset now) =>
        (now - IdleLifetime, now - Lifetime);

    public static Session Open(
        SessionId id,
        SubjectId subjectId,
        SignInMethod method,
        SessionToken token,
        DeviceName? device,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(token);
        return new(id, subjectId, method, token.Hash(), now, now, now) { Device = device };
    }

    /// <summary>
    /// Whether it is of that subject and nothing ended it since. A request may take longer than its session.
    /// </summary>
    public bool IsStillOf(Subject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return SubjectId == subject.Id && ProvenAt >= subject.SessionsValidFrom;
    }

    /// <summary>Whoever holds it proved again who they are.</summary>
    public void Prove(DateTimeOffset at) => ProvenAt = at > ProvenAt ? at : ProvenAt;
}
