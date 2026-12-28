using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Profiles.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Profiles;

internal sealed class ProfileChangedPublisher : IPublisher<ProfileChanged, ProfileChangedV1>
{
    public ProfileChangedV1 Map(ProfileChanged domainEvent) => new(domainEvent.BusinessId.Value, domainEvent.ChangedAt);
}
