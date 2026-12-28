using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Galleries.SettleGallery;

/// <summary>Shows every picture of a business that is open, and none of one that is not.</summary>
[System]
internal sealed record SettleGallery : ICommand<Result>;
