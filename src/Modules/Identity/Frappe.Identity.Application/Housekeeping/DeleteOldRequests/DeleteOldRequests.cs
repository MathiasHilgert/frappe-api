using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Housekeeping.DeleteOldRequests;

/// <summary>Deletes what is no longer of use, and with it what it tells of people.</summary>
[System]
internal sealed record DeleteOldRequests(DateTimeOffset AsOf) : ICommand<Result>;
