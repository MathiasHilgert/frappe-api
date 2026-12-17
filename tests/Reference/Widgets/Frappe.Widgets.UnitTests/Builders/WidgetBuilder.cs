namespace Frappe.Widgets.UnitTests.Builders;

/// <summary>Builds a valid widget; each test states only what matters to it.</summary>
internal sealed class WidgetBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);

    private string _name = "Sprocket";
    private int _parts = 2;
    private bool _archived;

    public static WidgetName Name(string value) => WidgetName.Create(value).Value;

    public static WidgetPartDraft Part(string name = "Bolt", int quantity = 4) =>
        new(Name(name), Quantity.Create(quantity).Value);

    public WidgetBuilder Named(string name)
    {
        _name = name;
        return this;
    }

    public WidgetBuilder WithParts(int count)
    {
        _parts = count;
        return this;
    }

    public WidgetBuilder Archived()
    {
        _archived = true;
        return this;
    }

    public Widget Build()
    {
        WidgetPartDraft[] parts = [.. Enumerable.Range(1, _parts).Select(index => Part($"Bolt {index}"))];
        var widget = Widget.Assemble(Name(_name), parts, Now).Value;
        if (_archived && widget.Archive(Now).IsFailure)
            throw new InvalidOperationException("A new widget can always be archived.");

        ((Frappe.Platform.Domain.IAggregateRoot)widget).ClearDomainEvents();
        return widget;
    }
}
