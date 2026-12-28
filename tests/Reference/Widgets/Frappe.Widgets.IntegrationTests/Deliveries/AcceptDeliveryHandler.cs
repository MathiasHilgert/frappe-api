namespace Frappe.Widgets.IntegrationTests.Deliveries;

/// <summary>Answers something else each time it runs, so an answer that repeats did not run it.</summary>
internal sealed class AcceptDeliveryHandler : ICommandHandler<AcceptDelivery, Result<Guid>>
{
    public ValueTask<Result<Guid>> Handle(AcceptDelivery command, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<Guid>>(Guid.CreateVersion7());
}
