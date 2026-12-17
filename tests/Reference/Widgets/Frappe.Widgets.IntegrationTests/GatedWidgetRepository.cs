using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Widgets.Infrastructure.Persistence.Widgets;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The real repository, with a gate after the name check: a held request has already seen that its name is free,
/// which is where two requests race.
/// </summary>
internal sealed class GatedWidgetRepository(WidgetRepository inner, WidgetGate gate, ICurrentPrincipal principal)
    : IWidgetRepository
{
    public Task<Widget?> GetAsync(WidgetId id, CancellationToken cancellationToken) =>
        inner.GetAsync(id, cancellationToken);

    public Task<Widget?> FindByContactAsync(ContactEmail contact, CancellationToken cancellationToken) =>
        inner.FindByContactAsync(contact, cancellationToken);

    public async Task<bool> HasWidgetNamedAsync(WidgetName name, CancellationToken cancellationToken)
    {
        var taken = await inner.HasWidgetNamedAsync(name, cancellationToken);
        if (principal.TenantId is { } tenant)
            await gate.PassAsync(tenant, cancellationToken);

        return taken;
    }

    public async Task<IReadOnlyList<Widget>> ListUntouchedSinceAsync(
        DateTimeOffset before,
        int limit,
        CancellationToken cancellationToken
    )
    {
        if (principal.TenantId is { } tenant)
            await gate.PassAsync(tenant, cancellationToken);

        return await inner.ListUntouchedSinceAsync(before, limit, cancellationToken);
    }

    public void Add(Widget widget) => inner.Add(widget);
}
