using Frappe.Results;

namespace Frappe.UseCases;

/// <summary>The port a caller takes to run a <typeparamref name="TQuery"/> that answers a <typeparamref name="TResult"/>.</summary>
/// <typeparam name="TQuery">The query.</typeparam>
/// <typeparam name="TResult">What the query answers on success.</typeparam>
public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    Task<Result<TResult>> Handle(TQuery query, CancellationToken cancellationToken);
}
