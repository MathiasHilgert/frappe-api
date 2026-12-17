using System.Collections;
using System.Reflection;
using Frappe.Hosting.Defaults;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Frappe.ArchitectureTests;

/// <summary>Rules over how the API is exposed.</summary>
public sealed class HttpTests
{
    private static readonly IReadOnlyList<Assembly> Everything =
    [
        .. PlatformAssemblies.ModuleApplication,
        .. PlatformAssemblies.ModuleInfrastructure,
        .. PlatformAssemblies.ModulePresentation,
        typeof(HostRole).Assembly,
        PlatformAssemblies.Http,
        System.Reflection.Assembly.Load("Frappe.Api"),
    ];

    [Test]
    public async Task Endpoints_AreMinimalApis_NeverControllersOrFastEndpoints()
    {
        var controllers = Everything
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => BaseTypes(type).Any(parent => parent.Name is "ControllerBase" or "Controller"))
            .Select(type => type.FullName!);
        var frameworks = Everything.SelectMany(assembly =>
            assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name =>
                    name.StartsWith("FastEndpoints", StringComparison.Ordinal)
                    || name.StartsWith("Microsoft.AspNetCore.OData", StringComparison.Ordinal)
                    || name.StartsWith("Swashbuckle", StringComparison.Ordinal)
                )
                .Select(name => $"{assembly.GetName().Name} -> {name}")
        );

        await Assert.That(controllers.ToArray()).IsEmpty();
        await Assert.That(frameworks.ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryQuery_ThatReturnsManyItems_ReturnsAPlatformPage()
    {
        var bare = PlatformAssemblies
            .ModuleApplication.SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type =>
                type.GetInterfaces()
                    .Where(contract =>
                        contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IQuery<>)
                    )
                    .Where(contract => CarriesABareCollection(contract.GetGenericArguments()[0]))
                    .Select(_ => type.FullName!)
            );

        await Assert.That(bare.ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryEndpoint_ThatReturnsManyItems_ReturnsAPlatformPage()
    {
        // A route handler is a lambda: the compiler puts it in the endpoint class or in a class nested in it.
        var bare = PlatformAssemblies
            .ModulePresentation.SelectMany(assembly => assembly.GetTypes())
            .Where(type => typeof(IEndpoint).IsAssignableFrom(type) && type.IsClass)
            .SelectMany(endpoint =>
                new[] { endpoint }
                    .Concat(endpoint.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                    .SelectMany(type =>
                        type.GetMethods(
                            BindingFlags.Instance
                                | BindingFlags.Static
                                | BindingFlags.Public
                                | BindingFlags.NonPublic
                                | BindingFlags.DeclaredOnly
                        )
                    )
                    .Where(method => CarriesABareCollection(method.ReturnType))
                    .Select(_ => endpoint.FullName!)
            );

        await Assert.That(bare.ToArray()).IsEmpty();
    }

    [Test]
    [Arguments(typeof(Result<IReadOnlyList<int>>), true)]
    [Arguments(typeof(int[]), true)]
    [Arguments(typeof(Task<Results<Ok<List<string>>, NotFound>>), true)]
    [Arguments(typeof(Task<Results<Ok<CursorPage<int>>, NotFound>>), false)]
    [Arguments(typeof(Result<OffsetPage<string>>), false)]
    [Arguments(typeof(Task<Ok<string>>), false)]
    public async Task BareCollection_IsRecognizedWhereverItIsNested(Type type, bool expected) =>
        await Assert.That(CarriesABareCollection(type)).IsEqualTo(expected);

    /// <summary>
    /// Whether a response type is, or wraps, a collection that is not inside a platform page. A string is a
    /// value, not a collection.
    /// </summary>
    private static bool CarriesABareCollection(Type type)
    {
        if (type == typeof(string))
            return false;

        if (type.IsArray || typeof(IEnumerable).IsAssignableFrom(type))
            return true;

        if (!type.IsGenericType)
            return false;

        var definition = type.GetGenericTypeDefinition();
        return definition != typeof(CursorPage<>)
            && definition != typeof(OffsetPage<>)
            && type.GetGenericArguments().Any(CarriesABareCollection);
    }

    private static IEnumerable<Type> BaseTypes(Type type)
    {
        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
            yield return parent;
    }
}
