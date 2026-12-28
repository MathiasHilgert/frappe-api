namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>Finds the business of a workshop, as the port of a module would.</summary>
internal interface IWorkshops
{
    ValueTask<Result<Guid>> TenantOfAsync(Guid workshop, Guid caller, string? key, CancellationToken cancellationToken);
}
