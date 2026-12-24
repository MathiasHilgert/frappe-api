using System.Globalization;
using Frappe.Audit.Domain;
using Frappe.Audit.Domain.Inspections;
using Frappe.Audit.Presentation.Entries.ListAuditEntries;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Presentation.Inspections;

/// <summary>
/// What the commands that show the audit take: <c>--entry</c>, <c>--from</c>, <c>--to</c>, <c>--actor-type</c>, <c>--actor-id</c>,
/// <c>--target-type</c>, <c>--target-id</c>, <c>--action</c>, <c>--kind</c>, <c>--result</c>, <c>--operation</c>,
/// <c>--limit</c> and <c>--after</c>, all of them optional.
/// </summary>
internal static class TrailOptions
{
    public const string UnreadableCode = "audit.query.unreadable";

    /// <summary>Their names, without the hyphens.</summary>
    public static readonly IReadOnlyCollection<string> Names =
    [
        "entry",
        "from",
        "to",
        "actor-type",
        "actor-id",
        "target-type",
        "target-id",
        "action",
        "kind",
        "result",
        "operation",
        "limit",
        "after",
    ];

    /// <summary>Reads them, and gives every wrong one at once.</summary>
    public static Result<T> Read<T>(
        IReadOnlyDictionary<string, string> options,
        Func<TrailSearch, AuditEntryKind?, AuditEntryResult?, T> create
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(create);
        var v = new RequestValidator();
        var from = v.Field("from", Moment(Of("from")));
        var search = new TrailSearch
        {
            Entry = v.Field("entry", Id(Of("entry"))) is { } entry ? new(entry) : null,
            From = from,
            To = v.Field("to", After(from, Moment(Of("to")))),
            ActorType = v.Field("actor-type", AuditKey.KindOf(Of("actor-type"), Of("actor-id"))),
            ActorId = v.Field("actor-id", AuditKey.Optional(Of("actor-id"))),
            TargetType = v.Field("target-type", AuditKey.KindOf(Of("target-type"), Of("target-id"))),
            TargetId = v.Field("target-id", AuditKey.Optional(Of("target-id"))),
            Action = v.Field("action", AuditKey.Optional(Of("action"))),
            OperationId = v.Field("operation", Id(Of("operation"))) is { } operation ? new(operation) : null,
            After = v.Field("after", Id(Of("after"))) is { } after ? new(after) : null,
            Size = v.Field("limit", TrailSize.Create(Of("limit"))),
        };
        var kind = v.Choice<AuditEntryKind>("kind", Of("kind"));
        var result = v.Choice<AuditEntryResult>("result", Of("result"));
        return v.Build(() => create(search, kind, result));

        string? Of(string name) => options.GetValueOrDefault(name);
    }

    /// <summary>An end that is no later than the start would find nothing, and look as if nothing had happened.</summary>
    private static Result<DateTimeOffset?> After(DateTimeOffset? from, Result<DateTimeOffset?> to) =>
        to.IsSuccess && to.Value <= from
            ? Error.Validation(ListAuditEntriesRequest.EndsBeforeItStartsCode, "It must be later than 'from'.")
            : to;

    private static Result<DateTimeOffset?> Moment(string? text)
    {
        if (text is null)
            return Result.Of<DateTimeOffset?>(null);

        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var moment
        )
            ? Result.Of<DateTimeOffset?>(moment)
            : Error.Validation(UnreadableCode, "It is not a moment: write 2026-12-31 or 2026-12-31T23:59:00Z.");
    }

    private static Result<Guid?> Id(string? text)
    {
        if (text is null)
            return Result.Of<Guid?>(null);

        return Guid.TryParse(text, out var id)
            ? Result.Of<Guid?>(id)
            : Error.Validation(UnreadableCode, "It is not an id.");
    }
}
