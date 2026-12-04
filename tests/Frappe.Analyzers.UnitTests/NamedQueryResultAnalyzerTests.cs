using System.Globalization;

namespace Frappe.Analyzers.UnitTests;

/// <summary>FRP006 (CQRS-09): a query never answers a collection.</summary>
public sealed class NamedQueryResultAnalyzerTests
{
    private const string Application = "Frappe.Sample.Application";

    [Test]
    [Arguments("OrderList")]
    [Arguments("string")]
    [Arguments("string?")]
    [Arguments("int")]
    public async Task A_query_that_answers_a_named_type_or_a_string_is_not_reported(string result)
    {
        // Arrange
        var query = Query(result);

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new NamedQueryResultAnalyzer(), Application, false, query);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    [Arguments("OrderList[]")]
    [Arguments("IReadOnlyList<OrderList>")]
    [Arguments("List<OrderList>")]
    [Arguments("IEnumerable<int>")]
    [Arguments("Dictionary<int, OrderList>")]
    public async Task A_query_that_answers_a_collection_is_reported(string result)
    {
        // Arrange
        var query = Query(result);

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new NamedQueryResultAnalyzer(), Application, false, query);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP006"]);
    }

    [Test]
    public async Task A_query_that_answers_a_collection_in_test_code_is_not_reported()
    {
        // Arrange
        var query = Query("IReadOnlyList<OrderList>");

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new NamedQueryResultAnalyzer(), "Frappe.Sample.UnitTests", true, query);

        // Assert
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task A_query_that_answers_a_collection_through_a_generic_base_record_is_reported_once()
    {
        // Arrange
        const string query = """
            using System.Collections.Generic;
            using Frappe.UseCases;

            namespace Frappe.Sample.Application.Orders;

            internal abstract record PagedQuery<TResult> : IQuery<TResult>;

            internal record GetOrdersQuery : PagedQuery<List<string>>;

            internal sealed record GetOpenOrdersQuery : GetOrdersQuery;
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new NamedQueryResultAnalyzer(), Application, false, query);

        // Assert
        await Assert.That(diagnostics.Select(d => d.GetMessage(CultureInfo.InvariantCulture)))
            .IsEquivalentTo([
                "CQRS-09: the query GetOrdersQuery answers the collection System.Collections.Generic.List<string>; " +
                "a query never answers a collection: answer a named type that holds it",
            ]);
    }

    [Test]
    public async Task A_query_that_answers_a_collection_through_a_derived_interface_is_reported()
    {
        // Arrange
        const string query = """
            using System.Collections.Generic;
            using Frappe.UseCases;

            namespace Frappe.Sample.Application.Orders;

            internal interface IOrderQuery<TResult> : IQuery<TResult>;

            internal sealed record GetOrdersQuery : IOrderQuery<List<string>>;
            """;

        // Act
        var diagnostics = await AnalyzerRun.DiagnosticsIn(new NamedQueryResultAnalyzer(), Application, false, query);

        // Assert
        await Assert.That(diagnostics.Select(d => d.Id)).IsEquivalentTo(["FRP006"]);
    }

    private static string Query(string result) => $$"""
        using System.Collections.Generic;
        using Frappe.UseCases;

        namespace Frappe.Sample.Application.Orders;

        internal sealed record OrderList(IReadOnlyList<string> Products);

        internal sealed record GetOrdersQuery(string? Product) : IQuery<{{result}}>;
        """;
}
