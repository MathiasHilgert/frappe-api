using Frappe.Media.Domain;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Galleries.FollowBusiness;

/// <summary>A business is closed, suspended or open again: its pictures are hidden or shown.</summary>
[System]
internal sealed record FollowBusiness(BusinessChange Change, Revision Revision) : ICommand<Result>;
