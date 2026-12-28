using Frappe.Media.Application.Ports;

namespace Frappe.Media.IntegrationTests.Store;

/// <summary>The health of the dependencies when the store of the pictures is out of reach.</summary>
internal sealed class StoreDown : IDependencyHealth
{
    public bool IsAvailable(Type port) => port != typeof(IPictureStore);
}
