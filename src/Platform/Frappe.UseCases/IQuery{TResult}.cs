using System.Diagnostics.CodeAnalysis;

namespace Frappe.UseCases;

/// <summary>
/// Marks a query that answers a <typeparamref name="TResult"/>: its handler implements
/// <see cref="IQueryHandler{TQuery, TResult}"/>.
/// </summary>
/// <typeparam name="TResult">What the query answers on success.</typeparam>
[SuppressMessage(
    "Major Code Smell",
    "S2326:Unused type parameters should be removed",
    Justification = "The handler port reads TResult from the marker's constraint.")]
public interface IQuery<TResult>;
