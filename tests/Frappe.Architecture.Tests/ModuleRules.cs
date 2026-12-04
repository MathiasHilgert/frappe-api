using Microsoft.CodeAnalysis;

namespace Frappe.Architecture.Tests;

/// <summary>
/// The shape of a module (S2, S8, S9), as pure functions over its built assemblies. Each returns its violations; every message starts
/// with the rule id and names the offender (S11).
/// </summary>
internal static class ModuleRules
{
    private const string HostBuilder = "Microsoft.Extensions.Hosting.IHostApplicationBuilder";
    private const string RouteBuilder = "Microsoft.AspNetCore.Routing.IEndpointRouteBuilder";
    private const string InternalsVisibleTo = "System.Runtime.CompilerServices.InternalsVisibleToAttribute";

    /// <summary>Every rule by its id.</summary>
    public static readonly IReadOnlyDictionary<string, Func<LoadedModule, IReadOnlySet<string>, IEnumerable<string>>> ById =
        new Dictionary<string, Func<LoadedModule, IReadOnlySet<string>, IEnumerable<string>>>(StringComparer.Ordinal)
        {
            ["MOD-01"] = (module, _) => OneAdd(module),
            ["MOD-02"] = (module, _) => AtMostOneMap(module),
            ["MOD-03"] = (module, _) => OnlyTheDoorIsPublic(module),
            ["MOD-05"] = OtherModulesOnlyThroughContracts,
        };

    /// <summary>The violations of the rule <paramref name="id"/> by every module in <paramref name="modules"/>.</summary>
    public static List<string> Check(string id, IReadOnlyList<LoadedModule> modules)
    {
        var names = modules.Select(module => module.Name).ToHashSet(StringComparer.Ordinal);
        return [.. modules.SelectMany(module => ById[id](module, names))];
    }

    /// <summary>
    /// MOD-01: a module has exactly one <c>public static IHostApplicationBuilder Add&lt;M&gt;(this IHostApplicationBuilder builder)</c>, in a
    /// public static class <c>&lt;M&gt;Module</c> of the assembly <c>Frappe.&lt;M&gt;.Infrastructure</c>.
    /// </summary>
    private static List<string> OneAdd(LoadedModule module)
    {
        var name = $"Add{module.Name}";
        var shape = $"public static IHostApplicationBuilder {name}(this IHostApplicationBuilder builder) in a public static class "
            + $"{module.Name}Module of {Infrastructure(module)}";
        var methods = MethodsNamed(module, name);
        var right = methods.Where(method => IsAdd(module, method)).ToList();
        var violations = methods.Except(right, SymbolEqualityComparer.Default).Cast<IMethodSymbol>()
            .Select(method => $"MOD-01: {Describe(method)} must be {shape}.").ToList();
        if (methods.Count == 0)
        {
            violations.Add($"MOD-01: module {module.Name} declares no {name}; it must declare one, {shape}.");
        }

        if (right.Count > 1)
        {
            violations.Add($"MOD-01: module {module.Name} declares {right.Count} {name} ({string.Join(", ", right.Select(Describe))}); "
                + "it must declare one.");
        }

        return violations;
    }

    /// <summary>
    /// MOD-02: a module has at most one <c>public static IEndpointRouteBuilder Map&lt;M&gt;(this IEndpointRouteBuilder routes)</c>, in a
    /// public static class of its <c>.Api</c> assembly.
    /// </summary>
    private static List<string> AtMostOneMap(LoadedModule module)
    {
        var name = $"Map{module.Name}";
        var methods = MethodsNamed(module, name);
        var right = methods.Where(method => IsMap(module, method)).ToList();
        var violations = methods.Except(right, SymbolEqualityComparer.Default).Cast<IMethodSymbol>()
            .Select(method => $"MOD-02: {Describe(method)} must be public static IEndpointRouteBuilder {name}(this IEndpointRouteBuilder "
                + $"routes) in a public static class of {Api(module)}.")
            .ToList();
        if (right.Count > 1)
        {
            violations.Add($"MOD-02: module {module.Name} declares {right.Count} {name} ({string.Join(", ", right.Select(Describe))}); "
                + "it may declare one.");
        }

        return violations;
    }

    /// <summary>
    /// MOD-03: a module's assemblies expose only <c>&lt;M&gt;Module</c> of <c>Frappe.&lt;M&gt;.Infrastructure</c>, its routes class and
    /// the types of <c>Frappe.&lt;M&gt;.Contracts</c>; everything else is internal.
    /// </summary>
    private static IEnumerable<string> OnlyTheDoorIsPublic(LoadedModule module) =>
        module.Assemblies.SelectMany(assembly => TypesOf(assembly.GlobalNamespace)
            .Where(type => IsVisibleOutside(type) && !IsDoor(module, assembly, type))
            .Select(type => $"MOD-03: {assembly.Name} exposes {type.ToDisplayString()}; only {module.Name}Module of "
                + $"{Infrastructure(module)}, its routes class and the types of Frappe.{module.Name}.Contracts may be public, everything "
                + "else is internal."));

    /// <summary>
    /// MOD-05: a module's assembly references another module only through <c>Frappe.&lt;Other&gt;.Contracts</c>, and grants
    /// <c>InternalsVisibleTo</c> only to the module's own assemblies and its test assemblies.
    /// </summary>
    private static IEnumerable<string> OtherModulesOnlyThroughContracts(LoadedModule module, IReadOnlySet<string> modules) =>
        module.Assemblies.SelectMany(assembly => ReferencesInside(module, assembly, modules).Concat(FriendsOutside(module, assembly)));

    private static IEnumerable<string> ReferencesInside(LoadedModule module, IAssemblySymbol assembly, IReadOnlySet<string> modules) =>
        assembly.Modules.SelectMany(part => part.ReferencedAssemblies)
            .Select(reference => (Name: reference.Name, Module: LoadedModule.NameOf(reference.Name)))
            .Where(reference => reference.Module is not null && reference.Module != module.Name && modules.Contains(reference.Module)
                && reference.Name != $"Frappe.{reference.Module}.Contracts")
            .Select(reference => $"MOD-05: {assembly.Name} references {reference.Name}; module {module.Name} may reach module "
                + $"{reference.Module} only through Frappe.{reference.Module}.Contracts.");

    private static IEnumerable<string> FriendsOutside(LoadedModule module, IAssemblySymbol assembly) =>
        assembly.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == InternalsVisibleTo)
            .Select(attribute => ((string?)attribute.ConstructorArguments[0].Value ?? string.Empty).Split(',')[0].Trim())
            .Where(friend => friend != $"Frappe.{module.Name}" && !friend.StartsWith($"Frappe.{module.Name}.", StringComparison.Ordinal))
            .Select(friend => $"MOD-05: {assembly.Name} grants InternalsVisibleTo {friend}; only module {module.Name}'s own assemblies "
                + $"(Frappe.{module.Name}.*) and its test assemblies may see its internals.");

    private static bool IsAdd(LoadedModule module, IMethodSymbol method) =>
        IsExtensionOf(method, HostBuilder)
        && method.ContainingType.Name == $"{module.Name}Module"
        && method.ContainingAssembly.Name == Infrastructure(module);

    private static bool IsMap(LoadedModule module, IMethodSymbol method) =>
        IsExtensionOf(method, RouteBuilder) && method.ContainingAssembly.Name == Api(module);

    /// <summary>
    /// Whether <paramref name="method"/> is <c>public static T Name(this T value)</c> in a public static top-level class, with
    /// <paramref name="type"/> as T.
    /// </summary>
    private static bool IsExtensionOf(IMethodSymbol method, string type) =>
        method is { DeclaredAccessibility: Accessibility.Public, IsStatic: true, IsExtensionMethod: true, Parameters.Length: 1 }
        && method.ContainingType is { DeclaredAccessibility: Accessibility.Public, IsStatic: true, ContainingType: null }
        && method.ReturnType.ToDisplayString() == type
        && method.Parameters[0].Type.ToDisplayString() == type;

    /// <summary>
    /// Whether <paramref name="type"/> is a type of the module's Contracts, the module class (it declares an Add that MOD-01 accepts) or
    /// the routes class (it declares a Map that MOD-02 accepts); a name alone makes no door.
    /// </summary>
    private static bool IsDoor(LoadedModule module, IAssemblySymbol assembly, INamedTypeSymbol type) =>
        assembly.Name == $"Frappe.{module.Name}.Contracts"
        || type.GetMembers($"Add{module.Name}").OfType<IMethodSymbol>().Any(method => IsAdd(module, method))
        || type.GetMembers($"Map{module.Name}").OfType<IMethodSymbol>().Any(method => IsMap(module, method));

    private static bool IsVisibleOutside(INamedTypeSymbol type) =>
        type.DeclaredAccessibility == Accessibility.Public && (type.ContainingType is null || IsVisibleOutside(type.ContainingType));

    private static List<IMethodSymbol> MethodsNamed(LoadedModule module, string name) =>
        [.. module.Assemblies.SelectMany(assembly => TypesOf(assembly.GlobalNamespace))
            .SelectMany(type => type.GetMembers(name).OfType<IMethodSymbol>())
            .Where(method => method.MethodKind == MethodKind.Ordinary)];

    private static IEnumerable<INamedTypeSymbol> TypesOf(INamespaceOrTypeSymbol container) =>
        container.GetMembers().SelectMany(member => member switch
        {
            INamespaceSymbol space => TypesOf(space),
            INamedTypeSymbol type => [type, .. TypesOf(type)],
            _ => [],
        });

    private static string Api(LoadedModule module) => $"Frappe.{module.Name}.Api";

    private static string Infrastructure(LoadedModule module) => $"Frappe.{module.Name}.Infrastructure";

    private static string Describe(IMethodSymbol method) => $"{method.ToDisplayString()} in {method.ContainingAssembly.Name}";
}
