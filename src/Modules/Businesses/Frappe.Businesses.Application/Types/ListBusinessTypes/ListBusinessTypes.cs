using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Types.ListBusinessTypes;

/// <summary>What a business can be, to choose from. The catalogue is the same for everybody.</summary>
[Public]
internal sealed record ListBusinessTypes(OffsetRequest Page) : IQuery<Result<OffsetPage<BusinessTypeSummary>>>;
