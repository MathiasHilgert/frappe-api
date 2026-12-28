using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Frappe.Widgets.Application.Photos;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.TranslateDescription;
using Frappe.Widgets.Infrastructure.Acme;
using Frappe.Widgets.Infrastructure.Calibrator;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Widgets.Infrastructure;

public sealed class WidgetsModule : IModule
{
    public string Name => "widgets";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<WidgetsDbContext>();
        module.Services.TryAddScoped<DescriptionTranslator>();
        module.Services.TryAddScoped<PhotoKeeper>();
        module.AddGateway<ICalibrationGateway, CalibratorGateway, CalibratorOptions>(
            CalibratorOptions.Section,
            Criticality.Degradable
        );
        module
            .Services.AddOptions<AcmeOptions>()
            .Bind(module.Configuration.GetSection(AcmeOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AcmeOptions>, AcmeOptionsValidator>()
        );
    }
}
