using Frappe.Identity.Contracts.Events;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Identity.Application.Profile.UpdateProfile;

internal sealed class AccountProfileChangedPublisher : IPublisher<ProfileChanged, AccountProfileChangedV1>
{
    public AccountProfileChangedV1 Map(ProfileChanged domainEvent) => new(domainEvent.SubjectId.Value, domainEvent.At);
}
