using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.Application.Materials.AnnounceMaterialPrice;

internal sealed class AnnounceMaterialPriceHandler(IMaterialPriceRepository prices)
    : ICommandHandler<AnnounceMaterialPrice, Result>
{
    public async ValueTask<Result> Handle(AnnounceMaterialPrice command, CancellationToken cancellationToken)
    {
        var price = await prices.GetAsync(command.Material, cancellationToken);
        if (price is null)
            return MaterialErrors.PriceNotFound(command.Material);

        price.Announce(command.PerKilo.Value);
        return Result.Success;
    }
}
