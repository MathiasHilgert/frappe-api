namespace Frappe.Identity.Domain.Subjects;

/// <summary>One way a subject proves who it is. Another way is another part, next to this one.</summary>
internal sealed class Password
{
    private Password(PasswordHash hash, DateTimeOffset changedAt)
    {
        Hash = hash;
        ChangedAt = changedAt;
    }

    public PasswordHash Hash { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>
    /// When it was last chosen with a code of a mail, as they registered or with a reset; none when it never was.
    /// </summary>
    public DateTimeOffset? ProvenByMailAt { get; private set; }

    public static Password Set(PasswordHash hash, DateTimeOffset now) => new(hash, now);

    /// <summary>The first one, by whoever reads the mail of the account.</summary>
    public static Password SetByMail(PasswordHash hash, DateTimeOffset now) => new(hash, now) { ProvenByMailAt = now };

    /// <summary>Another password.</summary>
    public void Change(PasswordHash hash, DateTimeOffset now)
    {
        Hash = hash;
        ChangedAt = now;
    }

    /// <summary>Another password, by whoever reads the mail of the account.</summary>
    public void Reset(PasswordHash hash, DateTimeOffset now)
    {
        Change(hash, now);
        ProvenByMailAt = now;
    }

    /// <summary>The same password, kept in the way it is done today.</summary>
    public void Renew(PasswordHash hash) => Hash = hash;
}
