using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// How many times somebody offers a business to the same person, whatever the business. Each one is a mail, and it may be
/// withdrawn and made again.
/// </summary>
internal interface IOfferAllowance
{
    /// <summary>Takes one, or says how long until there is one.</summary>
    Task<TimeSpan?> TakeAsync(PersonId by, PersonId to, CancellationToken cancellationToken);
}
