using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.RefuseLogo;

internal sealed class RefuseLogoHandler(IProfileRepository profiles, ICurrentPrincipal caller)
    : ICommandHandler<RefuseLogo, Result>
{
    public async ValueTask<Result> Handle(RefuseLogo command, CancellationToken cancellationToken)
    {
        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        profile.Refuse(command.Picture, command.Revision, command.Reason);
        return Result.Success;
    }
}
