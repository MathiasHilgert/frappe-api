using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Materials.ListMaterials;

/// <summary>The catalogue is the same for every business, so anyone may read it.</summary>
[Public]
internal sealed record ListMaterials(OffsetRequest Page) : IQuery<Result<OffsetPage<MaterialSummary>>>;
