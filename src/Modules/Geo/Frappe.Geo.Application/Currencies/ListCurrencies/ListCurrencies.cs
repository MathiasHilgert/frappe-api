using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Currencies.ListCurrencies;

/// <summary>The currencies the platform accepts anywhere. The catalogue is the same for everyone, so anyone reads it.</summary>
[Public]
internal sealed record ListCurrencies(OffsetRequest Page) : IQuery<Result<OffsetPage<CurrencySummary>>>;
