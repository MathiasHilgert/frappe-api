using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Dependencies.Tests;

public sealed class GatewayCallsTests
{
    [Test]
    public async Task GatewayAskedOnce_IsNamedAsItsClientIs_AndNoOtherIs()
    {
        var module = new ModuleUnderTest();

        var returned = module.AskOnce<IGateway>();

        // The host takes the retries off by the name of the client, which is the name of the port.
        await using var provider = module.Services.BuildServiceProvider();
        var calls = provider.GetRequiredService<IOptions<GatewayCalls>>().Value;
        await Assert.That(returned).IsSameReferenceAs(module);
        await Assert.That(calls.AskedOnce).IsEquivalentTo(["IGateway"]);
    }

    [Test]
    public async Task NoGatewayIsAskedOnce_UntilAModuleSaysSo()
    {
        await using var provider = new ModuleUnderTest().Services.AddOptions().BuildServiceProvider();

        await Assert.That(provider.GetRequiredService<IOptions<GatewayCalls>>().Value.AskedOnce).IsEmpty();
    }

    [Test]
    public async Task AskOnce_NeedsAModule() =>
        await Assert
            .That(() => GatewayModuleBuilderExtensions.AskOnce<IGateway>(null!))
            .Throws<ArgumentNullException>();
}
