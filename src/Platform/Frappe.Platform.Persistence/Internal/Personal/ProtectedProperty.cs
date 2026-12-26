using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>A personal property of an entity, and where it is stored.</summary>
/// <param name="Property">The property.</param>
/// <param name="Stored">The column of its ciphertext.</param>
/// <param name="Lookup">The column of its hash; none when nobody looks for it.</param>
internal sealed record ProtectedProperty(PersonalProperty Property, IProperty Stored, IProperty? Lookup);
