using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests.Workshops;

internal sealed class OpenWorkshopHandler(
    IWidgetRepository widgets,
    ICurrentRequestKey key,
    ICurrentPrincipal caller,
    WorkshopWatch watch,
    TimeProvider time
) : ICommandHandler<OpenWorkshop, Result<WidgetId>>
{
    public async ValueTask<Result<WidgetId>> Handle(OpenWorkshop command, CancellationToken cancellationToken)
    {
        watch.Handled(caller.SubjectId!, caller.TenantId, key.Key);
        if (await widgets.HasWidgetNamedAsync(command.Name, cancellationToken))
            return WidgetErrors.NameTaken;

        var widget = Widget.Assemble(
            command.Name,
            [new(WidgetName.Create("Bolt").Value, Quantity.Create(1).Value)],
            time.GetUtcNow()
        );
        var assigned = widget.Value.AssignContact(command.Contact);
        if (assigned.IsFailure)
            return assigned.Error;

        widgets.Add(widget.Value);
        return widget.Value.Id;
    }
}
