using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

/// <summary>A child of <see cref="Widget"/>: only the widget creates and changes it.</summary>
internal sealed class WidgetPart : Entity<WidgetPartId>
{
    private WidgetPart(WidgetPartId id, WidgetName name, Quantity quantity)
        : base(id)
    {
        Name = name;
        Quantity = quantity;
    }

    public WidgetName Name { get; private set; }

    public Quantity Quantity { get; private set; }

    internal static WidgetPart From(WidgetPartDraft draft) => new(WidgetPartId.New(), draft.Name, draft.Quantity);

    internal void ChangeQuantity(Quantity quantity) => Quantity = quantity;
}
