using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Languages.ListLanguages;

/// <summary>The languages content can be written in. The catalogue is the same for everyone, so anyone reads it.</summary>
[Public]
internal sealed record ListLanguages(OffsetRequest Page) : IQuery<Result<OffsetPage<LanguageSummary>>>;
