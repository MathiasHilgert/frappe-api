using System.Reflection;
using Frappe.Hosting.Defaults;
using Frappe.Hosting.Defaults.Internal;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What <c>AddFrappeDefaults</c> registers for each role, read from the service collection itself.</summary>
public sealed class DefaultsWiringTests
{
    [Test]
    [Arguments(HostRole.Api)]
    [Arguments(HostRole.Worker)]
    [Arguments(HostRole.Jobs)]
    [Arguments(HostRole.Migrator)]
    public async Task EveryOptionsClassARoleBinds_HasItsValidatorRegistered(HostRole role)
    {
        var services = Defaults(role).Services;

        var bound = services
            .Select(descriptor => descriptor.ServiceType)
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IConfigureOptions<>))
            .Select(type => type.GetGenericArguments()[0])
            .Where(IsFrappeOptions)
            .Distinct()
            .ToList();
        var unvalidated = bound.Where(options =>
            !services.Any(descriptor => descriptor.ServiceType == typeof(IValidateOptions<>).MakeGenericType(options))
        );

        await Assert.That(bound).IsNotEmpty();
        await Assert.That(unvalidated.Select(type => type.Name).ToArray()).IsEmpty();
    }

    [Test]
    [Arguments(HostRole.Api)]
    [Arguments(HostRole.Worker)]
    [Arguments(HostRole.Jobs)]
    [Arguments(HostRole.Migrator)]
    public async Task EveryRole_ChecksRequiredDependenciesAsItStarts(HostRole role)
    {
        var services = Defaults(role).Services;

        var registered = services.Any(descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(RequiredDependenciesCheck)
        );

        await Assert.That(registered).IsTrue();
    }

    [Test]
    [Arguments(HostRole.Worker)]
    [Arguments(HostRole.Jobs)]
    public async Task OnlyTheApi_MapsEndpoints(HostRole role)
    {
        var builder = Defaults(role);
        builder.Configuration["Persistence:ConnectionString"] = "Host=127.0.0.1;Port=1";
        builder.Configuration["Nats:Servers:0"] = "nats://127.0.0.1:1";
        await using var app = builder.Build();

        var failure = await Assert.That(() => app.MapFrappe()).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("Only the Api host");
    }

    private static WebApplicationBuilder Defaults(HostRole role)
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddFrappeDefaults(role);
        return builder;
    }

    private static bool IsFrappeOptions(Type type) =>
        type.Assembly.GetName().Name!.StartsWith("Frappe.", StringComparison.Ordinal)
        && type.GetField("Section", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) is not null;
}
