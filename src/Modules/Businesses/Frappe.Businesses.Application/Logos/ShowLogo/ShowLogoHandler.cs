using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.ShowLogo;

internal sealed class ShowLogoHandler(IProfileRepository profiles, LogoKeeper logos, ICurrentPrincipal caller)
    : ICommandHandler<ShowLogo, Result>
{
    public async ValueTask<Result> Handle(ShowLogo command, CancellationToken cancellationToken)
    {
        if (await profiles.HoldAsync(caller.Business(), cancellationToken) is not { } profile)
            return BusinessErrors.NotFound;

        var before = ChosenLogo.Of(profile);
        if (!profile.Show(command.Logo, command.Revision))
            return Result.Success;

        logos.Tell(profile, before);
        profiles.KeepCard(profile);
        await profiles.KeepMailLogoAsync(profile.Id, command.Logo.Png, cancellationToken);
        return Result.Success;
    }
}
