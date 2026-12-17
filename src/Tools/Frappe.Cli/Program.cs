using System.CommandLine;
using Frappe.Cli.Alerts;
using Frappe.Cli.Contracts;
using Frappe.Cli.Local;
using Frappe.Cli.Migrations;
using Frappe.Cli.Scaffolding;

var root = new RootCommand("Generates and wires Frappe API code.")
{
    NewCommand.Create(),
    MigrationCommand.Create(),
    LocalCommand.Create(),
    ContractsCommand.Create(),
    AlertsCommand.Create(),
};

// An owner is written @team, which would otherwise mean "read the arguments from the file named team".
var parser = new ParserConfiguration { ResponseFileTokenReplacer = null };
return await root.Parse(args, parser).InvokeAsync();
