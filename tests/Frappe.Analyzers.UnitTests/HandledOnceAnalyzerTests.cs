using System.Globalization;

namespace Frappe.Analyzers.UnitTests;

/// <summary>FRP005 (CQRS-03): every message has exactly one handler in its assembly.</summary>
public sealed class HandledOnceAnalyzerTests
{
    private const string Application = "Frappe.Sample.Application";

    [Test]
    public async Task Messages_with_one_handler_each_are_not_reported()
    {
        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandledOnceAnalyzer(), Application, false, UseCaseSamples.Messages, UseCaseSamples.Handlers);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("internal sealed record CloseOrderCommand(int OrderId) : ICommand;")]
    [Arguments("internal sealed record CloseOrderCommand(int OrderId) : ICommand<int>;")]
    [Arguments("internal sealed record CloseOrderCommand(int OrderId) : IQuery<int>;")]
    public async Task A_message_without_a_handler_is_reported(string message)
    {
        // Arrange
        var source = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            {{message}}
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandledOnceAnalyzer(), Application, false, source);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP005"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture)).Contains("CloseOrderCommand has 0 handlers");
        }
    }

    [Test]
    public async Task A_message_with_two_handlers_is_reported()
    {
        // Arrange
        var second = UseCaseSamples.CloseOrderHandler("internal sealed class CloseOrderAgainHandler : ICommandHandler<CloseOrderCommand>");
        var first = UseCaseSamples.CloseOrderHandler("internal sealed class CloseOrderCommandHandler : ICommandHandler<CloseOrderCommand>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandledOnceAnalyzer(), Application, false, UseCaseSamples.CloseOrder, first, second);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP005"]);
            await Assert.That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains("CloseOrderCommand has 2 handlers in its assembly (CloseOrderAgainHandler, CloseOrderCommandHandler)");
        }
    }

    [Test]
    public async Task A_generic_message_handled_through_one_of_its_constructions_is_not_reported()
    {
        // Arrange
        const string source = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            internal sealed record Page<T>(T Item) : IQuery<T>;

            internal sealed class PageHandler : IQueryHandler<Page<int>, int>
            {
                public Task<Result<int>> Handle(Page<int> query, CancellationToken cancellationToken) =>
                    throw new System.NotSupportedException();
            }
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandledOnceAnalyzer(), Application, false, source);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task An_abstract_message_or_an_interface_that_extends_a_marker_is_not_a_message()
    {
        // Arrange
        const string source = $$"""
            {{UseCaseSamples.Usings}}

            namespace Frappe.Sample.Application.Orders;

            internal abstract record OrderCommand(int OrderId) : ICommand;

            internal interface IOrderQuery : IQuery<int>;
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new HandledOnceAnalyzer(), Application, false, source);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task A_message_without_a_handler_in_test_code_is_not_reported()
    {
        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(
            new HandledOnceAnalyzer(), "Frappe.Sample.UnitTests", true, UseCaseSamples.CloseOrder);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }
}
