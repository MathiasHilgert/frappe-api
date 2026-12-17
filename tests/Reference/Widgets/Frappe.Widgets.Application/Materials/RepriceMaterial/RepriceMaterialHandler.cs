using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.Application.Materials.RepriceMaterial;

internal sealed class RepriceMaterialHandler(IMaterialPriceRepository prices) : ICommandHandler<RepriceMaterial, Result>
{
    public async ValueTask<Result> Handle(RepriceMaterial command, CancellationToken cancellationToken)
    {
        var price = await prices.GetAsync(command.Material, cancellationToken);
        if (price is null)
        {
            // The first price of a material is not a change: nobody held another one.
            prices.Add(MaterialPrice.Quote(command.Material, command.PerKilo.Value));
            return Result.Success;
        }

        price.Reprice(command.PerKilo.Value);
        return Result.Success;
    }
}
