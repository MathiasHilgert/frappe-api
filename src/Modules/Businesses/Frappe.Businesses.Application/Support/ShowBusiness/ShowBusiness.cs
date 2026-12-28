using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.ShowBusiness;

/// <summary>What support has to know of the business of the work before it does anything: ids and dates, and nobody by name.</summary>
[System, Audited]
internal sealed record ShowBusiness : IQuery<Result<BusinessFile>>;
