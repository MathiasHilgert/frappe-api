namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What proves that a stretch of the audit is as it was: a text that says what there was in it, and the signature of that
/// text. Each one names the one before, so none can be taken away. Whoever has the public key can check it with no part of
/// the platform.
/// </summary>
/// <param name="Run">Which one, counting from one with no gap.</param>
/// <param name="Text">What is signed, as JSON.</param>
/// <param name="Signature">ECDSA over P-256 and SHA-256, in DER and base 64.</param>
/// <param name="Reaches">
/// Everything written before this moment is in it or in one before, as the text says; none when nobody can say.
/// </param>
/// <param name="IsRestart">Whether it is the first since somebody started again, which covers all there was.</param>
public sealed record AuditSeal(long Run, string Text, string Signature, DateTimeOffset? Reaches, bool IsRestart = false)
{
    /// <summary>Whether both say the same, signature included.</summary>
    public bool IsSameAs(AuditSeal other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return string.Equals(Text, other.Text, StringComparison.Ordinal)
            && string.Equals(Signature, other.Signature, StringComparison.Ordinal);
    }
}
