using System.Globalization;

namespace Frappe.Analyzers.UnitTests;

/// <summary>FRP004 (CQRS-02): a handler is a top-level, non-generic, internal sealed class named after the one message it handles.</summary>
public sealed class HandlerShapeAnalyzerTests
{
    private const string Application = "Frappe.Sample.Application";

    [Test]
    public async Task A_handler_written_the_one_way_is_not_reported()
    {
        // Arrange
        var handler = UseCaseSamples.CloseOrderHandler("internal sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerShapeAnalyzer(), Application, false, UseCaseSamples.Messages, UseCaseSamples.Handlers, UseCaseSamples.CloseOrder, handler);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("public sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>", "is not internal sealed")]
    [Arguments("internal class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>", "is not internal sealed")]
    [Arguments("internal sealed record CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>", "is not a class")]
    [Arguments("internal sealed class CloseOrderCommandHandler<T> : ICommandHandler<CloseOrderCommand>", "is generic")]
    [Arguments("file sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>", "is file-local")]
    [Arguments("internal sealed class CloseOrderHandler : ICommandHandler<CloseOrderCommand>", "is not named CloseOrderCommandHandler")]
    public async Task A_handler_of_another_shape_is_reported(string declaration, string flaw)
    {
        // Arrange
        var handler = UseCaseSamples.CloseOrderHandler(declaration);

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandlerShapeAnalyzer(), Application, false, UseCaseSamples.CloseOrder, handler);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP004"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains(flaw);
        }
    }

    [Test]
    public async Task A_nested_handler_is_reported()
    {
        // Arrange
        const string handler = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            internal static class Orders
            {
                internal sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>
                {
                    public Task<Result> Handle(CloseOrderCommand command, CancellationToken cancellationToken) =>
                        throw new System.NotSupportedException();
                }
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandlerShapeAnalyzer(), Application, false, UseCaseSamples.CloseOrder, handler);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP004"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains("is nested in another type");
        }
    }

    [Test]
    public async Task A_handler_that_implements_two_ports_is_reported()
    {
        // Arrange
        const string handler = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            internal sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>, IQueryHandler<GetOrdersQuery, string?>
            {
                public Task<Result> Handle(CloseOrderCommand command, CancellationToken cancellationToken) =>
                    throw new System.NotSupportedException();

                public Task<Result<string?>> Handle(GetOrdersQuery query, CancellationToken cancellationToken) =>
                    throw new System.NotSupportedException();
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerShapeAnalyzer(), Application, false, UseCaseSamples.Messages, UseCaseSamples.CloseOrder, handler);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP004"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains("implements more than one handler port");
        }
    }

    [Test]
    public async Task A_handler_of_a_message_that_is_not_a_record_is_reported()
    {
        // Arrange
        const string useCase = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            internal sealed class ArchiveOrderCommand : ICommand;

            internal sealed class ArchiveOrderCommandHandler : ICommandHandler<ArchiveOrderCommand>
            {
                public Task<Result> Handle(ArchiveOrderCommand command, CancellationToken cancellationToken) =>
                    throw new System.NotSupportedException();
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandlerShapeAnalyzer(), Application, false, useCase);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP004"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains("ArchiveOrderCommand, which is not a record");
        }
    }

    [Test]
    [Arguments("Frappe.Sample.Infrastructure")]
    [Arguments("Frappe.Sample.Api")]
    [Arguments("Frappe.Api")]
    public async Task A_handler_in_production_code_outside_an_Application_assembly_is_reported(string assemblyName)
    {
        // Arrange
        var handler = UseCaseSamples.CloseOrderHandler("internal sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandlerShapeAnalyzer(), assemblyName, false, UseCaseSamples.CloseOrder, handler);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP004"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains("outside a Frappe.<M>.Application assembly");
        }
    }

    [Test]
    public async Task A_fake_handler_in_test_code_is_not_reported()
    {
        // Arrange
        var fake = UseCaseSamples.CloseOrderHandler("public class FakeCloseOrder : ICommandHandler<CloseOrderCommand>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandlerShapeAnalyzer(), "Frappe.Sample.UnitTests", true, UseCaseSamples.CloseOrder, fake);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }
}
