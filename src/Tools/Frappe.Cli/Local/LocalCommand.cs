using System.CommandLine;

namespace Frappe.Cli.Local;

internal static class LocalCommand
{
    public static Command Create()
    {
        var force = new Option<bool>("--force")
        {
            Description =
                "Replaces existing secrets. The local database must then be reset, because its passwords change.",
        };

        var init = new Command(
            "init",
            "Creates the secrets of the local environment: deploy/.env and the NATS certificates and keys."
        )
        {
            force,
        };
        init.SetAction(parse => LocalEnvironment.Initialize(Repository.Root(), parse.GetValue(force), Console.Out));

        return new Command("local", "Prepares the local environment.") { init };
    }
}
