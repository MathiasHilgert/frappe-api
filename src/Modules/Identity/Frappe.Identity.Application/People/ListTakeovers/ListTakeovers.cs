using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.People.ListTakeovers;

/// <summary>Another module asks when somebody else had the account of a person.</summary>
[System]
internal sealed record ListTakeovers(SubjectId Person) : IQuery<Result<Takeovers>>;
