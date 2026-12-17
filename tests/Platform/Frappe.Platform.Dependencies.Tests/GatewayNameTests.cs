namespace Frappe.Platform.Dependencies.Tests;

public sealed class GatewayNameTests
{
    [Test]
    [Arguments(typeof(IGateway), "gateway")]
    [Arguments(typeof(IAsyncDisposable), "async-disposable")]
    public async Task Gateway_IsShownByThePort_WithoutItsPrefix(Type port, string name) =>
        await Assert.That(GatewayModuleBuilderExtensions.NameOf(port)).IsEqualTo(name);
}
