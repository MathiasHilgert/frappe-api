using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

/// <summary>What a machine made of a description.</summary>
/// <param name="Language">The language it translated it to.</param>
/// <param name="Text">What it says there.</param>
/// <param name="Of">The fingerprint of the original it translated.</param>
internal sealed record MachineTranslation(Locale Language, string Text, string Of);
