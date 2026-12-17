namespace Frappe.Widgets.Infrastructure.Calibrator;

/// <summary>A job as the provider shows it. It never leaves this adapter.</summary>
/// <param name="Reference">The external reference the module gave.</param>
/// <param name="Status">The provider's own words: <c>done</c>, <c>refused</c> or <c>undone</c>.</param>
internal sealed record CalibratorJob(string Reference, string Status);
