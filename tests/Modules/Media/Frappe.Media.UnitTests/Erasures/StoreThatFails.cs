using Frappe.Media.Application.Ports;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Media.UnitTests.Erasures;

/// <summary>A store that cannot delete what is of one business.</summary>
internal sealed class StoreThatFails(TenantId broken) : IPictureStore
{
    public Task<bool> DeleteAllOfAsync(TenantId tenant, CancellationToken cancellationToken) =>
        Task.FromResult(tenant != broken);

    public ValueTask<PictureUpload> SignUploadAsync(
        PictureId picture,
        PictureFormat format,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public Task<bool> ShowAsync(PictureId picture, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task HideAllAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task DeleteAsync(PictureId picture, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
