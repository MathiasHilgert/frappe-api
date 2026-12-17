using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ledger.RecordLedgerEntry;

[System]
internal sealed record RecordLedgerEntry(WidgetId WidgetId, LedgerKind Kind) : ICommand<Result>;
