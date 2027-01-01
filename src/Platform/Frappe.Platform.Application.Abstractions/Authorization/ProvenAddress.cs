namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>What a good link proves: that whoever has it reads that address.</summary>
/// <param name="LinkId">
/// What the link was sent for, the same however many times it is sent. An account is made with it once, ever: the address
/// may be free again when its account moves to another one, and the link still goes around in a mailbox.
/// </param>
/// <param name="Address">The address, as an account writes it: without capitals, and its domain as it is read.</param>
public sealed record ProvenAddress(Guid LinkId, string Address)
{
    /// <summary>Nothing of it: the generated one would put an address in a log.</summary>
    public override string ToString() => "***";
}
