using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>The businesses a test has: what is added, and what is stored.</summary>
internal sealed class FakeBusinesses : IBusinessRepository, IProfileRepository, IBusinessReader
{
    public List<Business> Added { get; } = [];

    public List<Profile> Profiles { get; } = [];

    public StoredBusiness? Stored { get; set; }

    void IBusinessRepository.Add(Business business) => Added.Add(business);

    void IProfileRepository.Add(Profile profile) => Profiles.Add(profile);

    public Task<StoredBusiness?> FindAsync(BusinessId id, PersonId owner, CancellationToken cancellationToken) =>
        Task.FromResult(Stored?.Profile.Id == id ? Stored : null);
}
