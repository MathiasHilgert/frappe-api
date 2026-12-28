using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.GetBusiness;

internal sealed class GetBusinessHandler(
    IBusinessReader businesses,
    BusinessPresenter presenter,
    ICurrentPrincipal caller
) : IQueryHandler<GetBusiness, Result<BusinessResponse>>
{
    public async ValueTask<Result<BusinessResponse>> Handle(GetBusiness query, CancellationToken cancellationToken) =>
        await businesses.FindAsync(caller.Business(), caller.Person(), cancellationToken) is { } stored
            ? presenter.Present(stored)
            : BusinessErrors.NotFound;
}
