using Microsoft.CodeAnalysis;

namespace Frappe.Architecture.Tests;

/// <summary>
/// Each rule of the shape of a module fails on a module built to break it, compiled in memory and read back as metadata like a built
/// module (S11): a rule that cannot fail proves nothing.
/// </summary>
public sealed class BrokenModuleTests
{
    [Test]
    public async Task An_add_in_the_api_assembly_breaks_MOD_01()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithAddInItsApi());

        // Act
        var violations = ModuleRules.Check("MOD-01", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-01", "Frappe.Broken.Api.BrokenModule.AddBroken"));
    }

    [Test]
    public async Task An_add_in_an_unsuffixed_assembly_breaks_MOD_01()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithAddInAnUnsuffixedAssembly());

        // Act
        var violations = ModuleRules.Check("MOD-01", modules);

        // Assert
        await Assert.That(violations)
            .Contains(violation => Names(violation, "MOD-01", "Frappe.Broken.BrokenModule.AddBroken", " in Frappe.Broken must "));
    }

    [Test]
    public async Task A_map_outside_the_api_assembly_breaks_MOD_02()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithMapOutsideItsApi());

        // Act
        var violations = ModuleRules.Check("MOD-02", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-02", "Frappe.Broken", "MapBroken"));
    }

    [Test]
    public async Task A_public_helper_breaks_MOD_03()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithAPublicHelper());

        // Act
        var violations = ModuleRules.Check("MOD-03", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-03", "Frappe.Broken", "BrokenHelper"));
    }

    [Test]
    public async Task A_second_module_class_without_an_add_breaks_MOD_03()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithASecondModuleClass());

        // Act
        var violations = ModuleRules.Check("MOD-03", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-03", "Frappe.Broken.Other.BrokenModule"));
    }

    [Test]
    public async Task An_api_class_with_a_map_property_breaks_MOD_03()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithAMapProperty());

        // Act
        var violations = ModuleRules.Check("MOD-03", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-03", "Frappe.Broken.Api", "BrokenRoutes"));
    }

    [Test]
    public async Task A_reference_to_another_module_outside_its_contracts_breaks_MOD_05()
    {
        // Arrange
        var other = BrokenModule.Other();
        var modules = ModuleLoader.FromImages(other, BrokenModule.UsingTheInsideOf(other));

        // Act
        var violations = ModuleRules.Check("MOD-05", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-05", "Frappe.Broken", "Frappe.Other"));
    }

    [Test]
    public async Task Internals_visible_to_another_module_break_MOD_05()
    {
        // Arrange
        var modules = ModuleLoader.FromImages(BrokenModule.WithInternalsVisibleTo("Frappe.Other.UnitTests"));

        // Act
        var violations = ModuleRules.Check("MOD-05", modules);

        // Assert
        await Assert.That(violations).Contains(violation => Names(violation, "MOD-05", "Frappe.Broken", "Frappe.Other.UnitTests"));
    }

    /// <summary>Whether <paramref name="violation"/> starts with <paramref name="rule"/> and names every <paramref name="offenders"/>.</summary>
    private static bool Names(string violation, string rule, params string[] offenders) =>
        violation.StartsWith($"{rule}:", StringComparison.Ordinal)
        && offenders.All(offender => violation.Contains(offender, StringComparison.Ordinal));

    /// <summary>The module <c>Broken</c>, built in memory with one flaw each.</summary>
    private static class BrokenModule
    {
        private const string Usings = """
            using Microsoft.AspNetCore.Routing;
            using Microsoft.Extensions.Hosting;
            """;

        /// <summary>The module's Add, well-formed but in <c>Frappe.Broken.Api</c>.</summary>
        public static MetadataReference WithAddInItsApi() => Emit("Frappe.Broken.Api", """
            namespace Frappe.Broken.Api;

            public static class BrokenModule
            {
                public static IHostApplicationBuilder AddBroken(this IHostApplicationBuilder builder) => builder;
            }
            """);

        /// <summary>The module's Add, well-formed but in <c>Frappe.Broken</c>, an assembly with no suffix.</summary>
        public static MetadataReference WithAddInAnUnsuffixedAssembly() => Emit("Frappe.Broken", """
            namespace Frappe.Broken;

            public static class BrokenModule
            {
                public static IHostApplicationBuilder AddBroken(this IHostApplicationBuilder builder) => builder;
            }
            """);

        /// <summary>The module's Map, well-formed but in <c>Frappe.Broken</c>.</summary>
        public static MetadataReference WithMapOutsideItsApi() => Emit("Frappe.Broken", """
            namespace Frappe.Broken;

            public static class BrokenEndpoints
            {
                public static IEndpointRouteBuilder MapBroken(this IEndpointRouteBuilder routes) => routes;
            }
            """);

        /// <summary>A public class that is neither the module class, its routes class nor in its Contracts.</summary>
        public static MetadataReference WithAPublicHelper() => Emit("Frappe.Broken", """
            namespace Frappe.Broken;

            public sealed class BrokenHelper;
            """);

        /// <summary>A well-formed module class, plus a second public class of the same name in another namespace and with no Add.</summary>
        public static MetadataReference WithASecondModuleClass() => Emit("Frappe.Broken.Infrastructure", """
            namespace Frappe.Broken
            {
                public static class BrokenModule
                {
                    public static IHostApplicationBuilder AddBroken(this IHostApplicationBuilder builder) => builder;
                }
            }

            namespace Frappe.Broken.Other
            {
                public static class BrokenModule;
            }
            """);

        /// <summary>A public class of <c>Frappe.Broken.Api</c> whose <c>MapBroken</c> is a property, not the routes method.</summary>
        public static MetadataReference WithAMapProperty() => Emit("Frappe.Broken.Api", """
            namespace Frappe.Broken.Api;

            public sealed class BrokenRoutes
            {
                public int MapBroken { get; set; }
            }
            """);

        /// <summary>Grants its internals to <paramref name="friend"/>.</summary>
        public static MetadataReference WithInternalsVisibleTo(string friend) => Emit("Frappe.Broken", $$"""
            [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("{{friend}}")]

            namespace Frappe.Broken;

            internal sealed class BrokenHelper;
            """);

        /// <summary>The module <c>Other</c>, whose assembly <c>Frappe.Other</c> holds its inside, not its Contracts.</summary>
        public static MetadataReference Other() => Emit("Frappe.Other", """
            namespace Frappe.Other;

            public sealed class OtherCounter
            {
                public int Count { get; set; }
            }
            """);

        /// <summary>Uses a type of <paramref name="other"/>, so the reference stays in the emitted assembly.</summary>
        public static MetadataReference UsingTheInsideOf(MetadataReference other) => Emit("Frappe.Broken", [other], """
            namespace Frappe.Broken;

            internal static class BrokenReader
            {
                public static int Read() => new Frappe.Other.OtherCounter().Count;
            }
            """);

        private static MetadataReference Emit(string assembly, string source) => Emit(assembly, [], source);

        private static MetadataReference Emit(string assembly, MetadataReference[] references, string source) =>
            Frappe.Testing.Compilation.SampleCompilation.Emit(assembly, references, Usings + Environment.NewLine + source);
    }
}
