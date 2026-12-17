namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>What a caller presents to prove who it is, as it arrived: a scheme and an opaque value.</summary>
/// <param name="Scheme">The name of the scheme, which selects the authenticator.</param>
/// <param name="Value">The credential itself. Never logged.</param>
public sealed record Credential(string Scheme, string Value)
{
    /// <summary>Never prints the value.</summary>
    public override string ToString() => Scheme;
}
