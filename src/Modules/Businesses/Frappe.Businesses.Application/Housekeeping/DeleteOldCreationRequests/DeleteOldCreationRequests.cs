using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.DeleteOldCreationRequests;

/// <summary>Forgets the requests that nobody will send again.</summary>
[System]
internal sealed record DeleteOldCreationRequests(DateTimeOffset AsOf) : ICommand<Result>;
