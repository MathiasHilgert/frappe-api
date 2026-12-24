namespace Frappe.Audit.Domain.Seals;

/// <summary>Something that is not as it was sealed.</summary>
/// <param name="Number">The seal it was found with.</param>
/// <param name="Problem">What is wrong, by its code.</param>
/// <param name="Detail">Where, by codes and ids: it names nobody.</param>
internal sealed record BrokenSeal(SealNumber Number, string Problem, string Detail);
