using Frappe.Hosting.Defaults.Internal;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

public sealed class RequiredDependenciesTests
{
    private static readonly ModuleDescriptor[] Modules = [new("samples", [typeof(RequiredDependenciesTests).Assembly])];

    [Test]
    public async Task MessageRequiringAPortNobodyRegistered_FailsTheStart_NamingBoth()
    {
        var check = new RequiredDependenciesCheck(Modules, []);

        var failure = await Assert
            .That(() => check.StartAsync(CancellationToken.None))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(ChargeSample));
        await Assert.That(failure.Message).Contains(nameof(ISampleGateway));
    }

    [Test]
    public async Task MessageRequiringARegisteredPort_Starts()
    {
        var check = new RequiredDependenciesCheck(
            Modules,
            [new DependencyRegistration("sample-gateway", Criticality.Degradable, typeof(ISampleGateway))]
        );

        await check.StartAsync(CancellationToken.None);
    }

    [Test]
    public async Task PortWithSideEffects_WithNoGateway_FailsTheStart_AndNamesIt()
    {
        var check = new RequiredDependenciesCheck(
            [new("charges", [System.Reflection.Assembly.Load("Frappe.Widgets.Application")])],
            []
        );

        var failure = await Assert
            .That(() => check.StartAsync(CancellationToken.None))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("AddGateway");
    }

#pragma warning disable SA1201 // The sample message and its port sit next to the tests that read them.
    internal interface ISampleGateway;

    [System, Requires<ISampleGateway>]
    internal sealed record ChargeSample : ICommand<Result>;
#pragma warning restore SA1201
}
