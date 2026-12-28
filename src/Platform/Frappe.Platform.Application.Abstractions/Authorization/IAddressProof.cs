namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Knows links that a module sent to a mail address. Whoever has the token of one reads that mail, so they need no code
/// to prove it. The module that keeps the accounts asks, and does not learn what the link was for; each module that
/// sends such links gives one with <c>module.ProvesAddresses</c>.
/// </summary>
public interface IAddressProof
{
    /// <summary>
    /// The address the token was sent to; <see langword="null"/> when this module did not send it, or it is good no
    /// more. It is asked inside a unit of work of no tenant, and changes nothing.
    /// </summary>
    /// <param name="token">What whoever asks says they have. It may be anything.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<string?> FindAddressAsync(string token, CancellationToken cancellationToken);
}
