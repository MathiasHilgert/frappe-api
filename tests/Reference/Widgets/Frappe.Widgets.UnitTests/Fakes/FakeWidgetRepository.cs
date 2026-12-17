namespace Frappe.Widgets.UnitTests.Fakes;

/// <summary>An in-memory repository: additions are staged and reach the store only when the unit of work commits.</summary>
internal sealed class FakeWidgetRepository(WidgetStore store) : IWidgetRepository
{
    private readonly List<Widget> _staged = [];

    public FakeWidgetRepository()
        : this(new WidgetStore()) { }

    public IReadOnlyList<Widget> Staged => _staged;

    public Task<Widget?> GetAsync(WidgetId id, CancellationToken cancellationToken) =>
        Task.FromResult(store.Committed.Concat(_staged).FirstOrDefault(widget => widget.Id == id));

    public Task<Widget?> FindByContactAsync(ContactEmail contact, CancellationToken cancellationToken) =>
        Task.FromResult(store.Committed.Concat(_staged).FirstOrDefault(widget => widget.Contact == contact));

    public Task<bool> HasWidgetNamedAsync(WidgetName name, CancellationToken cancellationToken) =>
        Task.FromResult(store.Committed.Concat(_staged).Any(widget => widget.Name == name));

    public Task<IReadOnlyList<Widget>> ListUntouchedSinceAsync(
        DateTimeOffset before,
        int limit,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException("When a widget last changed is known only to the database.");

    public void Add(Widget widget) => _staged.Add(widget);

    public void Commit()
    {
        store.Committed.AddRange(_staged);
        _staged.Clear();
    }
}
