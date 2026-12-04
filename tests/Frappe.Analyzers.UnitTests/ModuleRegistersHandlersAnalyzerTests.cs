namespace Frappe.Analyzers.UnitTests;

/// <summary>FRP007 (CQRS-12): <c>&lt;M&gt;Module.Add&lt;M&gt;</c> calls the module's <c>Add&lt;M&gt;Handlers</c> directly in its body.</summary>
public sealed class ModuleRegistersHandlersAnalyzerTests
{
    private const string Infrastructure = "Frappe.Sample.Infrastructure";

    private const string Handlers = """
        using Microsoft.Extensions.DependencyInjection;

        namespace Frappe.Sample.Application;

        internal static class SampleHandlers
        {
            internal static IServiceCollection AddSampleHandlers(this IServiceCollection services) => services;
        }
        """;

    [Test]
    public async Task A_module_that_calls_its_handlers_registration_is_not_reported()
    {
        // Arrange
        var module = Module("return services.AddSampleHandlers();", usings: "using Frappe.Sample.Application;");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, false, Handlers, module);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task A_module_that_does_not_call_its_handlers_registration_is_reported()
    {
        // Arrange
        var module = Module("return services;");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, false, Handlers, module);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP007"]);
    }

    [Test]
    public async Task A_module_that_calls_its_handlers_registration_only_through_a_helper_is_reported()
    {
        // Arrange
        const string helper = """
            private static IServiceCollection Register(IServiceCollection services) =>
                Frappe.Sample.Application.SampleHandlers.AddSampleHandlers(services);
            """;
        var module = Module("return Register(services);", helper);

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, false, Handlers, module);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP007"]);
    }

    [Test]
    public async Task A_module_without_a_visible_handlers_registration_is_not_reported()
    {
        // Arrange
        var module = Module("return services;");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, false, module);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task A_module_in_test_code_is_not_reported()
    {
        // Arrange
        var module = Module("return services;");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, true, Handlers, module);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("return builder;", "FRP007")]
    [Arguments("builder.Services.AddSampleHandlers();\n        return builder;", null)]
    public async Task A_module_written_in_an_extension_block_is_checked(string body, string? expected)
    {
        // Arrange
        var module = $$"""
            using Frappe.Sample.Application;
            using Microsoft.Extensions.Hosting;

            namespace Frappe.Sample.Infrastructure;

            public static class SampleModule
            {
                extension(IHostApplicationBuilder builder)
                {
                    public IHostApplicationBuilder AddSample()
                    {
                        {{body}}
                    }
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new ModuleRegistersHandlersAnalyzer(), Infrastructure, false, Handlers, module);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(expected is null ? Array.Empty<string>() : [expected]);
    }

    private static string Module(string body, string helper = "", string usings = "") => $$"""
        {{usings}}
        using Microsoft.Extensions.DependencyInjection;

        namespace Frappe.Sample.Infrastructure;

        public static class SampleModule
        {
            public static IServiceCollection AddSample(this IServiceCollection services)
            {
                {{body}}
            }

            {{helper}}
        }
        """;
}
