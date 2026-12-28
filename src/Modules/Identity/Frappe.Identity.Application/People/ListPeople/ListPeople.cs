using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.ListPeople;

/// <summary>Another module asks who the people it knows are.</summary>
[System]
internal sealed record ListPeople(IReadOnlyList<SubjectId> People) : IQuery<Result<KnownPeople>>;
