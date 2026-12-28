using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Creations;

/// <summary>
/// A request that created a business, by the <c>Idempotency-Key</c> of whoever sent it. The same one sent again, because
/// its answer was lost, is given that business and creates no other.
/// </summary>
[NotAudited("It is kept for a day, to know a request that is sent again. The business it created is audited.")]
internal sealed class CreationRequest(
    PersonId personId,
    string key,
    string requestHash,
    BusinessId businessId,
    DateTimeOffset createdAt
)
{
    public const int MaxKeyLength = 255;

    /// <summary>For how long it is known. Whoever tries again does it in minutes.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(1);

    public PersonId PersonId { get; private set; } = personId;

    public string Key { get; private set; } = key;

    /// <summary>Tells the same request from another one with its key.</summary>
    public string RequestHash { get; private set; } = requestHash;

    public BusinessId BusinessId { get; private set; } = businessId;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
}
