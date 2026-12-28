using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests.Routes;

/// <summary>
/// No route says which module it is of, so what it starts with belongs to one: below <c>/me</c>, below a business and
/// everywhere else.
/// </summary>
public sealed class RouteOwnerTests
{
    private const string Orders = "orders";

    private const string Businesses = "businesses";

    [Test]
    [Arguments(typeof(GlobalEndpointAt<MyInvitations>), typeof(GlobalEndpointAt<MyInvitation>), "'me/Invitations'")]
    [Arguments(typeof(GlobalEndpointAt<Me>), typeof(GlobalEndpointAt<Me>), "'me'")]
    [Arguments(
        typeof(TenantEndpointAt<Invitations>),
        typeof(TenantEndpointAt<Invitation>),
        "'businesses/{businessId}/Invitations'"
    )]
    public async Task TwoModules_WithTheSameName_FailTheStart(Type first, Type second, string named)
    {
        var failure = await Assert
            .That(() => StartAsync((Orders, first), ("access", second)))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(named).And.Contains($"'{Orders}'");
    }

    [Test]
    [Arguments(typeof(GlobalEndpointAt<Mine>), "name of its resource")]
    [Arguments(typeof(TenantEndpointAt<Anything>), "name of its resource")]
    [Arguments(typeof(TenantEndpointAt<Itself>), "owns the tenants")]
    [Arguments(typeof(GlobalEndpointAt<All>), "owns the tenants")]
    public async Task RouteThatSaysNotWhoseItIs_FailsTheStart(Type endpoint, string named)
    {
        var failure = await Assert.That(() => StartAsync((Orders, endpoint))).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(named);
    }

    [Test]
    public async Task ModuleThatOwnsTheTenants_MapsNothingBelowTheCollection()
    {
        var failure = await Assert
            .That(() => StartAsync((Businesses, typeof(GlobalEndpointAt<OneOfAll>))))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("nothing below it");
    }

    [Test]
    public async Task EachModule_WithItsOwnNames_Starts()
    {
        await using var edge = await StartAsync(
            ("identity", typeof(GlobalEndpointAt<Me>)),
            ("identity", typeof(GlobalEndpointAt<MySession>)),
            (Businesses, typeof(GlobalEndpointAt<All>)),
            (Businesses, typeof(TenantEndpointAt<Itself>)),
            (Businesses, typeof(GlobalEndpointAt<MyInvitations>)),
            (Businesses, typeof(GlobalEndpointAt<MyInvitation>)),
            (Businesses, typeof(TenantEndpointAt<Invitations>)),
            (Orders, typeof(TenantEndpointAt<Order>)),
            // The same word somewhere else is another thing.
            (Orders, typeof(GlobalEndpointAt<Invitations>))
        );

        await Assert.That(edge).IsNotNull();
    }

    /// <summary>The module called businesses owns the tenants, in every test.</summary>
    private static Task<ApiEdge> StartAsync(params (string Module, Type Endpoint)[] endpoints) =>
        ApiEdge.StartAsync(services: services =>
        {
            Type[] handlers = [typeof(ReadEverythingHandler), typeof(ReadGuardedHandler)];
            services
                .AddSingleton(new TenantOwner(Businesses))
                .AddSingleton(new ModuleDescriptor("hosts", [new OnlyTheseTypes(handlers)]))
                .AddScoped<IQueryHandler<ReadEverything, Result<string>>, ReadEverythingHandler>()
                .AddScoped<IQueryHandler<ReadGuarded, Result<string>>, ReadGuardedHandler>();
            foreach (var (module, endpoint) in endpoints)
                services.AddSingleton(new ModuleDescriptor(module, [new OnlyTheseTypes(endpoint)]));
        });

    private sealed class All : IRoute
    {
        public static string Pattern => "/businesses";
    }

    private sealed class OneOfAll : IRoute
    {
        public static string Pattern => "/businesses/{id:guid}/everything";
    }

    private sealed class Itself : IRoute
    {
        public static string Pattern => string.Empty;
    }

    private sealed class Anything : IRoute
    {
        public static string Pattern => "/{anything}";
    }

    private sealed class Order : IRoute
    {
        public static string Pattern => "/orders/{orderId:guid}";
    }

    private sealed class Invitations : IRoute
    {
        public static string Pattern => "/invitations";
    }

    private sealed class Invitation : IRoute
    {
        public static string Pattern => "/Invitations/{invitationId:guid}";
    }

    private sealed class Me : IRoute
    {
        public static string Pattern => "/me";
    }

    private sealed class Mine : IRoute
    {
        public static string Pattern => "/me/{anything}";
    }

    private sealed class MySession : IRoute
    {
        public static string Pattern => "/me/sessions/current";
    }

    private sealed class MyInvitations : IRoute
    {
        public static string Pattern => "/me/invitations";
    }

    private sealed class MyInvitation : IRoute
    {
        public static string Pattern => "/me/Invitations/{invitationId:guid}";
    }
}
