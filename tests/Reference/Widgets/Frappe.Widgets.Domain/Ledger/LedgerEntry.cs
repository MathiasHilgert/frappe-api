using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Ledger;

/// <summary>
/// One line of what happened to a widget, written by the module's subscribers. Entries are never deduplicated
/// by the ledger itself, so a message processed twice shows as two lines.
/// </summary>
[AuditReadBy("widgets.widget.view")]
internal sealed class LedgerEntry : AggregateRoot<LedgerEntryId>
{
    private LedgerEntry(LedgerEntryId id, WidgetId widgetId, LedgerKind kind, DateTimeOffset recordedAt)
        : base(id)
    {
        WidgetId = widgetId;
        Kind = kind;
        RecordedAt = recordedAt;
    }

    public WidgetId WidgetId { get; private set; }

    public LedgerKind Kind { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public static LedgerEntry Record(WidgetId widgetId, LedgerKind kind, DateTimeOffset now) =>
        new(LedgerEntryId.New(), widgetId, kind, now);
}
