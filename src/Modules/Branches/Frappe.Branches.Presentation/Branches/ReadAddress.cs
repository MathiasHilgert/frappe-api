using Frappe.Branches.Domain.Places;

namespace Frappe.Branches.Presentation.Branches;

/// <summary>An address that was sent, once it was read.</summary>
internal sealed record ReadAddress(Address Address, LocalityCode Locality, bool ConfirmsDistance);
