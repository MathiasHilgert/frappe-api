using Frappe.Audit.Application.Entries.ListAuditEntries;
using Frappe.Audit.Domain;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Mvc;
using Query = Frappe.Audit.Application.Entries.ListAuditEntries.ListAuditEntries;

namespace Frappe.Audit.Presentation.Entries.ListAuditEntries;

/// <summary>What somebody looks for in the audit, as the query of the address has it.</summary>
/// <param name="From">From this moment on.</param>
/// <param name="To">Until this moment, which is left out.</param>
/// <param name="ActorType">A kind of actor. What they started and somebody else finished is found too.</param>
/// <param name="ActorId">Which one of that kind.</param>
/// <param name="TargetType">A kind of thing.</param>
/// <param name="TargetId">Which thing of that kind.</param>
/// <param name="Action">The code of an action.</param>
/// <param name="Kind">What the entry tells.</param>
/// <param name="Result">How it ended.</param>
/// <param name="OperationId">The entries of one run.</param>
/// <param name="Limit">How many.</param>
/// <param name="Cursor">What the page before gave, with the same filter.</param>
internal sealed record ListAuditEntriesRequest(
    [FromQuery(Name = "from")] DateTimeOffset? From,
    [FromQuery(Name = "to")] DateTimeOffset? To,
    [FromQuery(Name = "actorType")] string? ActorType,
    [FromQuery(Name = "actorId")] string? ActorId,
    [FromQuery(Name = "targetType")] string? TargetType,
    [FromQuery(Name = "targetId")] string? TargetId,
    [FromQuery(Name = "action")] string? Action,
    [FromQuery(Name = "kind")] string? Kind,
    [FromQuery(Name = "result")] string? Result,
    [FromQuery(Name = "operationId")] Guid? OperationId,
    [FromQuery(Name = "limit")] int? Limit,
    [FromQuery(Name = "cursor")] string? Cursor
)
{
    public const string EndsBeforeItStartsCode = "audit.query.ends_before_it_starts";

    public Result<Query> ToQuery()
    {
        var v = new RequestValidator();
        var filter = new EntryFilter
        {
            From = From,
            To = v.Field("to", End()),
            ActorType = v.Field("actorType", AuditKey.KindOf(ActorType, ActorId))?.Value,
            ActorId = v.Field("actorId", AuditKey.Optional(ActorId))?.Value,
            TargetType = v.Field("targetType", AuditKey.KindOf(TargetType, TargetId))?.Value,
            TargetId = v.Field("targetId", AuditKey.Optional(TargetId))?.Value,
            Action = v.Field("action", AuditKey.Optional(Action))?.Value,
            Kind = v.Choice<AuditEntryKind>("kind", Kind),
            Result = v.Choice<AuditEntryResult>("result", Result),
            OperationId = OperationId,
        };
        // The cursor is of this list, which reads it: it says more than the id every other one says.
        var page = v.Query(PageRequest.Create(Limit, cursor: null));
        return v.Build(() => new Query(filter, page.Limit, Cursor));
    }

    private Result<DateTimeOffset?> End() =>
        From is { } from && To is { } to && to <= from
            ? Error.Validation(EndsBeforeItStartsCode, "It must be later than 'from'.")
            : Frappe.Platform.Primitives.Result.Of(To);
}
