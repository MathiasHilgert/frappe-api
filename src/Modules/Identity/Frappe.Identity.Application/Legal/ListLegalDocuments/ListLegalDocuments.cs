using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.ListLegalDocuments;

/// <summary>The version in force of each document: what a sign-up has to accept.</summary>
[Public]
internal sealed record ListLegalDocuments(OffsetRequest Page) : IQuery<Result<OffsetPage<LegalDocumentSummary>>>;
