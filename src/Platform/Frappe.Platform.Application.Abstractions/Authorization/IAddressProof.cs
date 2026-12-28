namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Knows links that a module sent to a mail address. Whoever has the token of one reads that mail, so they need no code
/// to prove it. The module that keeps the accounts asks, and does not learn what the link was for; each module that
/// sends such links gives one with <c>module.ProvesAddresses</c>.
/// </summary>
/// <remarks>
/// A token opens an account, so whoever gives one answers for this:
/// <list type="bullet">
/// <item>Only the mail carries it. Whoever asked for the mail is never answered with it, and no log, event, message nor
/// audit has it: anybody could open an account for any address.</item>
/// <item>Nobody guesses it. It has at least 128 bits, says what it is for, and is compared in constant time. The module
/// that asks counts no wrong ones.</item>
/// <item>It is good for nothing once it was used, declined, taken back, sent again or let to expire.</item>
/// </list>
/// </remarks>
public interface IAddressProof
{
    /// <summary>
    /// The address the token was sent to; <see langword="null"/> when this module did not send it, or it is good no
    /// more. It is asked inside a unit of work of no tenant, and changes nothing.
    /// </summary>
    /// <param name="token">
    /// What whoever asks says they have. It may be anything, also what a database refuses to be given: look at its shape
    /// before looking for it.
    /// </param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<ProvenAddress?> FindAddressAsync(string token, CancellationToken cancellationToken);
}
