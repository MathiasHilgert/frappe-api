using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>What a machine made of a text.</summary>
/// <param name="Language">The language it was translated to.</param>
/// <param name="Text">What it says there.</param>
/// <param name="Of">The fingerprint of the original it translated.</param>
internal sealed record MachineTranslation(Locale Language, string Text, string Of);
