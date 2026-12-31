using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.GetMailLogo;

internal sealed class GetMailLogoHandler(IGetMailLogoQueryService logos, ICurrentPrincipal caller)
    : IQueryHandler<GetMailLogo, Result<KeptMailLogo>>
{
    public async ValueTask<Result<KeptMailLogo>> Handle(GetMailLogo query, CancellationToken cancellationToken) =>
        new KeptMailLogo(await logos.FindAsync(caller.Business(), cancellationToken));
}
