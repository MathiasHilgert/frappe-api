using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Frappe.Cli.Migrations;

/// <summary>The SQL the Migrator runs for a module, as text someone or something can review.</summary>
internal static class MigrationScript
{
    /// <summary>Prints every migration, or only the ones that follow <paramref name="after"/>.</summary>
    public static async Task<int> PrintAsync(string module, string? after, CancellationToken cancellationToken)
    {
        var project = Repository.InfrastructureOf(Repository.Root(), module);
        await using var context = await DesignTimeContext.LoadAsync(module, project, cancellationToken);

        var script = context.GetService<IMigrator>().GenerateScript(after);
        await Console.Out.WriteAsync(script.AsMemory(), cancellationToken);
        return 0;
    }
}
