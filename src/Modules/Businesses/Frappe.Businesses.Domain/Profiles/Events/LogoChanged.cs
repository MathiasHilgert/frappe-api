using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles.Events;

/// <summary>An owner chose another logo, or none. Whether it can be seen is known later.</summary>
internal sealed record LogoChanged(BusinessId BusinessId, PictureId? Picture, DateTimeOffset ChangedAt) : IDomainEvent;
