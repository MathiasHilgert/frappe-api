using System.Diagnostics;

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
        "Called",
        "--by",
        "Eva"
    )]
    public async Task JobsHost_WithACommand_RunsItAndEnds_AndNamesNobody(string said, params string[] args)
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
        var all = await output + await errors;

        await Assert.That(process.ExitCode).IsEqualTo(1);
        await Assert.That(all).Contains(said);
        await Assert.That(all).DoesNotContain("Eva");
    }
}
