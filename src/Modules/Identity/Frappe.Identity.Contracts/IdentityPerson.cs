using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts;

/// <summary>Who a person is.</summary>
/// <param name="Id">Their id.</param>
/// <param name="GivenName">What they are called.</param>
/// <param name="FamilyName">Their family name, when they gave one.</param>
/// <param name="Email">
/// Where they are written to, in lower case, with nothing around it and its domain as it is read. Whoever compares an
/// address with it, or keeps the hash of one, writes it the same way first, with <c>DeliverableAddress.Readable</c>.
/// </param>
/// <param name="Language">The language they are written in.</param>
[PersonalData]
public sealed record IdentityPerson(Guid Id, string GivenName, string? FamilyName, string Email, string Language)
{
    /// <summary>Only the id: the generated one would put a name and an address in a log.</summary>
    public override string ToString() => $"{nameof(IdentityPerson)} {Id:D}";
}
