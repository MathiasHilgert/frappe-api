using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Sessions.SignInWithPassword;

/// <summary>Somebody says who they are and proves it with their password.</summary>
/// <param name="Email">Who they say they are.</param>
/// <param name="Password">What proves it.</param>
/// <param name="Device">What they are on.</param>
/// <param name="Origin">Where the request comes from. Failures are counted by it for a while.</param>
[Public, Audited(Kind = AuditKind.Session), Slo(Availability = 99.9, LatencyP95Ms = 500)]
internal sealed record SignInWithPassword(Email Email, TypedPassword Password, DeviceName? Device, Origin Origin)
    : ICommand<Result<SessionResponse>>;
