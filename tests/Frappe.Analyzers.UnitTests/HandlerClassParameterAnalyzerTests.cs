namespace Frappe.Analyzers.UnitTests;

/// <summary>FRP008 (CQRS-13): no parameter in an <c>.Api</c> assembly is typed as a class that implements a handler port.</summary>
public sealed class HandlerClassParameterAnalyzerTests
{
    private const string Api = "Frappe.Sample.Api";

    [Test]
    public async Task A_port_parameter_is_not_reported()
    {
        // Arrange
        var endpoints = Endpoints("ICommandHandler<CancelOrderCommand>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerClassParameterAnalyzer(), Api, false, UseCaseSamples.Messages, UseCaseSamples.Handlers, endpoints);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task A_handler_class_parameter_in_a_delegate_and_in_a_private_method_is_reported()
    {
        // Arrange
        var endpoints = Endpoints("CancelOrderCommandHandler");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerClassParameterAnalyzer(), Api, false, UseCaseSamples.Messages, UseCaseSamples.Handlers, endpoints);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP008", "FRP008"]);
    }

    [Test]
    [Arguments("CancelOrderCommandHandler[]")]
    [Arguments("IEnumerable<CancelOrderCommandHandler>")]
    [Arguments("Lazy<CancelOrderCommandHandler>")]
    [Arguments("Lazy<IEnumerable<CancelOrderCommandHandler>[]>")]
    public async Task A_parameter_that_wraps_a_handler_class_is_reported(string parameter)
    {
        // Arrange
        var endpoints = $$"""
            {{UseCaseSamples.Usings}}
            using System;
            using System.Collections.Generic;
            using Frappe.Sample.Application.Orders;

            namespace Frappe.Sample.Api;

            internal static class OrderEndpoints
            {
                public static void Use({{parameter}} handlers) => GC.KeepAlive(handlers);
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerClassParameterAnalyzer(), Api, false, UseCaseSamples.Messages, UseCaseSamples.Handlers, endpoints);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP008"]);
    }

    [Test]
    [Arguments("Frappe.Sample.Infrastructure", false)]
    [Arguments("Frappe.Sample.Api", true)]
    public async Task A_handler_class_parameter_outside_an_Api_assembly_or_in_test_code_is_not_reported(string assemblyName, bool testCode)
    {
        // Arrange
        var endpoints = Endpoints("CancelOrderCommandHandler");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerClassParameterAnalyzer(), assemblyName, testCode, UseCaseSamples.Messages, UseCaseSamples.Handlers, endpoints);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    private static string Endpoints(string handler) => $$"""
        {{UseCaseSamples.Usings}}
        using Frappe.Sample.Application.Orders;
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Routing;

        namespace Frappe.Sample.Api;

        internal static class OrderEndpoints
        {
            public static void Map(IEndpointRouteBuilder routes) =>
                routes.MapPost("/orders/{id}/cancel", (int id, {{handler}} handler, CancellationToken cancellationToken) =>
                    Cancel(id, handler, cancellationToken));

            private static Task Cancel(int id, {{handler}} handler, CancellationToken cancellationToken) =>
                handler.Handle(new CancelOrderCommand(id), cancellationToken);
        }
        """;
}
