using Frappe.Platform.Application.Abstractions.Blobs;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>The health of the dependencies when the blob store is out of reach.</summary>
internal sealed class BlobsDown : IDependencyHealth
{
    public bool IsAvailable(Type port) => port != typeof(IBlobStore);
}
