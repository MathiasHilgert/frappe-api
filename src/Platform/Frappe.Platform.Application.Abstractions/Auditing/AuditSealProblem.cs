namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>Something that is not as it was sealed.</summary>
/// <param name="Run">The seal it was found with.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Detail">Where, by codes and ids: it names nobody.</param>
public sealed record AuditSealProblem(long Run, AuditSealProblemKind Kind, string Detail);
