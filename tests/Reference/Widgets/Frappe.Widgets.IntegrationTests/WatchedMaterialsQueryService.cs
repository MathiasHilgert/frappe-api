using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Widgets.Application.Materials.ListMaterials;
using Frappe.Widgets.Infrastructure.Persistence.Materials;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>The real query service, which also notes who read and in which tenant.</summary>
internal sealed class WatchedMaterialsQueryService(
    ListMaterialsQueryService inner,
    MaterialReads reads,
    ICurrentPrincipal principal
) : IListMaterialsQueryService
{
    public Task<IReadOnlyList<MaterialName>> ListAsync(int skip, int take, CancellationToken cancellationToken)
    {
        if (principal.SubjectId is { } subject)
            reads.Record(subject, principal.TenantId);

        return inner.ListAsync(skip, take, cancellationToken);
    }

    public Task<long> CountAsync(CancellationToken cancellationToken) => inner.CountAsync(cancellationToken);
}
