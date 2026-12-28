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

    /// <summary>The names of the cards that were written again.</summary>
    public List<string> Cards { get; } = [];

    public List<OwnershipTransfer> Transfers { get; } = [];

    public StoredBusiness? Stored { get; set; }

    /// <summary>The logo that the mails carry.</summary>
    public byte[]? MailLogo { get; private set; }

    void IBusinessRepository.Add(Business business) => Added.Add(business);

    void IBusinessRepository.Keep(OwnershipTransfer transfer) => Transfers.Add(transfer);

    Task<OwnershipTransfer?> IBusinessRepository.FindTransferAsync(
        BusinessId id,
        PersonId from,
        DateTimeOffset since,
        DateTimeOffset until,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            Transfers.Find(transfer =>
                transfer.UndoneAt is null && transfer.OfferedAt >= since && transfer.OfferedAt <= until
            )
        );

    Task<IReadOnlyList<BusinessId>> IBusinessRepository.ListOfAsync(
        PersonId primaryOwner,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException("It is asked to the database.");

    Task IBusinessRepository.ForgetAsync(BusinessId id, CancellationToken cancellationToken) => Task.CompletedTask;

    void IProfileRepository.Add(Profile profile) => Profiles.Add(profile);

    Task<Business?> IBusinessRepository.HoldAsync(BusinessId id, CancellationToken cancellationToken) =>
        Task.FromResult(Added.Find(business => business.Id == id));

    public Task<Profile?> HoldAsync(BusinessId id, CancellationToken cancellationToken) =>
        Task.FromResult(Profiles.Find(profile => profile.Id == id));

    public Task KeepMailLogoAsync(BusinessId id, byte[]? png, CancellationToken cancellationToken)
    {
        MailLogo = png;
        return Task.CompletedTask;
    }

    public void KeepCard(Profile profile) => Cards.Add(profile.Name.Value);

    public Task<StoredBusiness?> FindAsync(BusinessId id, PersonId owner, CancellationToken cancellationToken) =>
        Task.FromResult(Stored?.Profile.Id == id ? Stored : null);
}
