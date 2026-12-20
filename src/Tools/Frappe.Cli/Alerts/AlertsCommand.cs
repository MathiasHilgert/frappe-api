using System.CommandLine;
using Frappe.Cli.Modules;

namespace Frappe.Cli.Alerts;

internal static class AlertsCommand
{
    public static Command Create()
    {
        Command alerts = new(
            "alerts",
            "Prints the Prometheus alert rules: the baseline, one set per declared [Slo] and each module's [Alert]."
        );
        alerts.SetAction(
            async (_, cancellationToken) =>
            {
                var modules = await LoadedModules.LoadAsync(Repository.Root(), cancellationToken);
                var rules = AlertRules.Write(Objective.Of(modules), ModuleAlert.Of(modules));
                await Console.Out.WriteAsync(rules.AsMemory(), cancellationToken);
                return 0;
            }
        );
        return alerts;
    }
}
