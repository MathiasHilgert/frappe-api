namespace Frappe.Platform.Application.Abstractions;

/// <summary>The single handler of a query. It reads only through the query's own query-service port.</summary>
/// <typeparam name="TQuery">The query handled.</typeparam>
/// <typeparam name="T">The full result type: <c>Result&lt;TValue&gt;</c>.</typeparam>
public interface IQueryHandler<in TQuery, T>
    where TQuery : IQuery<T>
{
    ValueTask<T> Handle(TQuery query, CancellationToken cancellationToken);
}
