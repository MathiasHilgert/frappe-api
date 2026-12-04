namespace Frappe.Analyzers.UnitTests;

/// <summary>Messages and handlers written the one way (CQRS-02), one for each handler port, to start every case from.</summary>
internal static class UseCaseSamples
{
    /// <summary>The usings every sample of a use case needs.</summary>
    public const string Usings = """
        using System.Threading;
        using System.Threading.Tasks;
        using Frappe.Results;
        using Frappe.UseCases;
        """;

    /// <summary>A command that answers a value, a command that answers none and a query.</summary>
    public const string Messages = $$"""
        {{Usings}}

        namespace Frappe.Sample.Application.Orders;

        internal sealed record PlaceOrderCommand(string Product) : ICommand<int>;

        internal sealed record CancelOrderCommand(int OrderId) : ICommand;

        internal sealed record GetOrdersQuery(string? Product) : IQuery<string?>;
        """;

    /// <summary>One well-shaped handler for each message of <see cref="Messages"/>.</summary>
    public const string Handlers = $$"""
        {{Usings}}

        namespace Frappe.Sample.Application.Orders;

        internal sealed class PlaceOrderCommandHandler : ICommandHandler<PlaceOrderCommand, int>
        {
            public Task<Result<int>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken) =>
                throw new System.NotSupportedException();
        }

        internal sealed class CancelOrderCommandHandler : ICommandHandler<CancelOrderCommand>
        {
            public Task<Result> Handle(CancelOrderCommand command, CancellationToken cancellationToken) =>
                throw new System.NotSupportedException();
        }

        internal sealed class GetOrdersQueryHandler : IQueryHandler<GetOrdersQuery, string?>
        {
            public Task<Result<string?>> Handle(GetOrdersQuery query, CancellationToken cancellationToken) =>
                throw new System.NotSupportedException();
        }
        """;

    /// <summary>A public message of its own, so a public handler of it compiles.</summary>
    public const string CloseOrder = $$"""
        {{Usings}}

        namespace Frappe.Sample.Application.Orders;

        public sealed record CloseOrderCommand(int OrderId) : ICommand;
        """;

    /// <summary>A handler of <c>CloseOrderCommand</c> (<see cref="CloseOrder"/>) declared as <paramref name="declaration"/>.</summary>
    public static string CloseOrderHandler(string declaration) => $$"""
        {{Usings}}

        namespace Frappe.Sample.Application.Orders;

        {{declaration}}
        {
            public Task<Result> Handle(CloseOrderCommand command, CancellationToken cancellationToken) =>
                throw new System.NotSupportedException();
        }
        """;
}
