using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A picture that somebody uploaded to Media, which is who knows whether it is one.</summary>
internal sealed record PictureId(Guid Value) : IValueObject<Guid>;
