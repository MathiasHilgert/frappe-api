using System.CommandLine;
using System.Text.Json.Nodes;
using Frappe.Cli.Modules;

namespace Frappe.Cli.Contracts;

internal static class ContractsCommand
{
    public static Command Create()
    {
        Command export = new("export", "Prints the JSON schema of every integration event and asynchronous command.");
        export.SetAction(
            async (_, cancellationToken) =>
            {
                var modules = await LoadedModules.LoadAsync(Repository.Root(), cancellationToken);
                var text = ContractDocument.Write(ContractDocument.Messages(modules));
                await Console.Out.WriteAsync(text.AsMemory(), cancellationToken);
                return 0;
            }
        );

        Argument<FileInfo> before = new("before") { Description = "The exported contracts that are in use." };
        Argument<FileInfo> after = new("after") { Description = "The exported contracts to check." };
        Command compare = new("compare", "Fails when a message changed in a way its readers or senders cannot take.")
        {
            before,
            after,
        };
        compare.SetAction(
            (parse, cancellationToken) =>
                CompareAsync(
                    parse.GetRequiredValue(before).FullName,
                    parse.GetRequiredValue(after).FullName,
                    Console.Error,
                    cancellationToken
                )
        );

        return new Command("contracts", "Works with the messages modules exchange.") { export, compare };
    }

    internal static async Task<int> CompareAsync(
        string before,
        string after,
        TextWriter output,
        CancellationToken cancellationToken
    )
    {
        var breaking = ContractComparer.Compare(
            await ReadAsync(before, cancellationToken),
            await ReadAsync(after, cancellationToken)
        );
        foreach (var change in breaking)
            await output.WriteLineAsync(change.AsMemory(), cancellationToken);

        return breaking.Count == 0 ? 0 : 1;
    }

    private static async Task<JsonObject> ReadAsync(string path, CancellationToken cancellationToken) =>
        JsonNode.Parse(await File.ReadAllTextAsync(path, cancellationToken)) as JsonObject
        ?? throw new InvalidOperationException($"{path} holds no exported contracts.");
}
