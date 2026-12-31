using System.Diagnostics;
using System.Text.Json;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>The Jobs host as somebody runs it on the server: with a command, it does that and ends.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class OperatorCommandHostTests(HostsApp app)
{
    [Test]
    [Arguments("There is no command", "give-everything-back")]
    [Arguments("does not say who runs it", "give-account-back", "--email", "ana@example.com", "--reason", "Called")]
    [Arguments("does not say who runs it", "give-account-back", "--email", "ana@example.com", "--by", "Eva")]
    [Arguments(
        "email: It is not an e-mail address",
        "give-account-back",
        "--email",
        "ana",
        "--reason",
        "help",
        "--by",
        "Eva"
    )]
    [Arguments(
        "email: It is not an e-mail address",
        "give-account-back",
        "--email",
        "ana",
        "--reason",
        "-h",
        "--by",
        "Eva"
    )]
    [Arguments(
        "email: It is not an e-mail address",
        "give-account-back",
        "--email",
        "ana",
        "--reason",
        "Called",
        "--by",
        "Eva"
    )]
    public async Task JobsHost_WithACommand_RunsItAndEnds_AndNamesNobody(string said, params string[] args)
    {
        var (exit, output, errors) = await RunAsync(args);

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(errors).Contains(said);
        await Assert.That(output).IsEmpty();
        await Assert.That(errors).DoesNotContain("Eva");
    }

    /// <summary>Whoever looks for something in what a command shows gives it to another program, or keeps it.</summary>
    [Test]
    public async Task WhatACommandShows_IsAloneInTheStandardOutput()
    {
        string[] command = ["show-platform-audit", "--reason", "Called", "--by", "Eva"];
        await RunAsync(command);

        var (exit, output, errors) = await RunAsync(command);

        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(lines).IsNotEmpty();
        foreach (var line in lines)
            await Assert.That(JsonElement.Parse(line).ValueKind).IsEqualTo(JsonValueKind.Object);

        await Assert.That(errors).Contains("show-platform-audit: done.");
        await Assert.That(errors).DoesNotContain("Eva");
    }

    private async Task<(int Exit, string Output, string Errors)> RunAsync(string[] args)
    {
        ProcessStartInfo start = new("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Frappe.Jobs.dll"));
        foreach (var argument in args)
            start.ArgumentList.Add(argument);

        foreach (var (name, value) in app.Settings)
            start.Environment[name.Replace(":", "__", StringComparison.Ordinal)] = value;

        using var process = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var errors = process.StandardError.ReadToEndAsync(deadline.Token);
        await process.WaitForExitAsync(deadline.Token);
        return (process.ExitCode, await output, await errors);
    }
}
