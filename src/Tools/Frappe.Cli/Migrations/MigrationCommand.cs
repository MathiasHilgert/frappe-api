using System.CommandLine;

namespace Frappe.Cli.Migrations;

internal static class MigrationCommand
{
    public static Command Create()
    {
        var module = new Argument<string>("module") { Description = "The module, for example Widgets." };
        var name = new Argument<string>("name") { Description = "The migration's name, for example AddWidgetColor." };

        var add = new Command("add", "Adds a migration to a module from the changes in its EF Core model.")
        {
            module,
            name,
        };
        add.SetAction(
            (parse, cancellationToken) =>
                MigrationScaffolder.AddAsync(
                    parse.GetRequiredValue(module),
                    parse.GetRequiredValue(name),
                    cancellationToken
                )
        );

        Option<string?> after = new("--after") { Description = "Leaves out this migration and the ones before it." };
        var script = new Command("script", "Prints the SQL of a module's migrations.") { module, after };
        script.SetAction(
            (parse, cancellationToken) =>
                MigrationScript.PrintAsync(parse.GetRequiredValue(module), parse.GetValue(after), cancellationToken)
        );

        return new Command("migration", "Works with a module's database migrations.") { add, script };
    }
}
