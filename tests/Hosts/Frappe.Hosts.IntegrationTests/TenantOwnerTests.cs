using System.Reflection;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>One module keeps the tenants, and what it says of them replaces the stand-ins of the platform.</summary>
public sealed class TenantOwnerTests
{
    [Test]
    [Arguments("Development", "http://localhost")]
    [Arguments("Production", "http://api.example.com")]
    public async Task Owner_AnswersInPlaceOfThePlatform(string environment, string address)
    {
        await using var api = await ApiEdge.StartAsync(environment, address, services: services =>
            Declare("businesses", services)
        );
        await using var scope = api.Services.CreateAsyncScope();

        await Assert.That(scope.ServiceProvider.GetRequiredService<ITenantDirectory>()).IsTypeOf<Keeper>();
        await Assert.That(scope.ServiceProvider.GetRequiredService<IAuthorizer>()).IsTypeOf<Keeper>();
        await Assert.That(scope.ServiceProvider.GetRequiredService<ITenantLocales>()).IsTypeOf<Keeper>();
        await Assert.That(api.Services.GetRequiredService<TenantOwner>().Module).IsEqualTo("businesses");
    }

    [Test]
    public async Task SecondOwner_IsRefused_AndToldWhoTheFirstIs()
    {
        ServiceCollection services = new();
        Declare("businesses", services);

        var failure = await Assert.That(() => Declare("chains", services)).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("'chains'").And.Contains("'businesses'");
    }

    private static void Declare(string module, IServiceCollection services) =>
        new Module(module, services).OwnsTenants<Keeper, Keeper, Keeper>();

    private sealed record Module(string Name, IServiceCollection Services) : IModuleBuilder
    {
        public IConfiguration Configuration { get; } = new ConfigurationBuilder().Build();

        public IReadOnlyList<Assembly> Assemblies => [];
    }

    private sealed class Keeper : ITenantDirectory, IAuthorizer, ITenantLocales
    {
        public Task<IReadOnlyList<TenantId>> ListActiveAsync(
            TenantId? after,
            int limit,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<TenantId>> ListKeptAsync(
            TenantId? after,
            int limit,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Membership?> FindMembershipAsync(
            ICurrentPrincipal principal,
            TenantId tenant,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public bool IsAllowed(AuthorizationRequest request) => throw new NotSupportedException();

        public ValueTask<Locale?> DefaultOfAsync(TenantId tenant, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
