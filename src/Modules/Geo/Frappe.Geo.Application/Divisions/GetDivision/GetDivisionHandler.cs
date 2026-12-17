using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Divisions.GetDivision;

internal sealed class GetDivisionHandler(IGetDivisionQueryService divisions)
    : IQueryHandler<GetDivision, Result<DivisionDetails>>
{
    public async ValueTask<Result<DivisionDetails>> Handle(GetDivision query, CancellationToken cancellationToken)
    {
        var division = await divisions.GetAsync(query.Country, query.Code, cancellationToken);
        return division is null ? DivisionErrors.NotFound(query.Code) : division;
    }
}
