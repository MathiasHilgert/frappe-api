using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers;

/// <summary>The languages of a run whose caller named none.</summary>
/// <param name="System">The one of the texts of the system, which speaks fewer.</param>
/// <param name="Reader">The one of what a business writes.</param>
public sealed record SettledLocales(Locale System, Locale Reader);
