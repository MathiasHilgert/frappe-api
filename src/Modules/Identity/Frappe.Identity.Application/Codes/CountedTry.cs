using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Codes;

/// <summary>A try that was counted, and may now be compared.</summary>
/// <param name="Number">Which code of its request is being tried.</param>
/// <param name="Address">Where it was sent.</param>
internal sealed record CountedTry(int Number, Email Address);
