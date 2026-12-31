using System.Diagnostics;
using Frappe.Hosting.Defaults;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A host that is asked for something it does not know says what it does know and ends. Started in place of that, it
/// would be a second one next to the one that works.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class HostArgumentTests(HostsApp app)
{
    [Test]
    [Arguments("Api", "--help")]
    [Arguments("Worker", "-h")]
    [Arguments("Jobs", "--help")]
    [Arguments("Jobs", "help")]
    [Arguments("Jobs", "show-business", "--help")]
    public async Task Help_SaysWhatTheHostTakes_AndEndsWell(string host, params string[] args)
    {
        // With no setting at all: whoever asks for help may have none.
        var (exit, output, _) = await RunAsync(host, args, []);

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(output).Contains("--Section:Key=value").And.Contains("--help");
        await Assert.That(output).Contains("--probe");
        await Assert
            .That(output.Contains("  show-business --tenant <id>", StringComparison.Ordinal))
            .IsEqualTo(string.Equals(host, "Jobs", StringComparison.Ordinal));
        await Assert
            .That(output.Contains("  give-account-back\n", StringComparison.Ordinal))
            .IsEqualTo(string.Equals(host, "Jobs", StringComparison.Ordinal));
    }

    [Test]
    [Arguments("Api", "--halp")]
    [Arguments("Api", "show-business")]
    [Arguments("Api", "--port", "80")]
    [Arguments("Api", "--Api:MaxRequestBodyBytes")]
    [Arguments("Worker", "--verbose")]
    [Arguments("Worker", "--tenant=abc")]
    [Arguments("Jobs", "--halp")]
    [Arguments("Jobs", "show-busines")]
    [Arguments("Jobs", "--Scheduler:Off=true", "now")]
    public async Task ArgumentNobodyKnows_StartsNothing_AndTheHostSaysWhatItTakes(string host, params string[] args)
    {
        // With every setting it needs: it would start, and never end.
        var (exit, output, errors) = await RunAsync(host, args, app.Settings);

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(output).IsEmpty();
        await Assert.That(errors).Contains("--Section:Key=value");
        await Assert.That(errors).DoesNotContain("Application started");
    }

    /// <summary>It changes the database and has no probe.</summary>
    [Test]
    [Arguments("--help", 0)]
    [Arguments("--probe", 1)]
    [Arguments("--dry-run", 1)]
    [Arguments("--dry-run=true", 1)]
    [Arguments("--DryRun=", 1)]
    [Arguments("--Migrator= --Migrator:LockTimeout=00:00:05", null)]
    [Arguments("--help=true", 0)]
    [Arguments("--AllowedHosts=example.com", null)]
    [Arguments("--OTEL_EXPORTER_OTLP_ENDPOINT http://otel:4317", null)]
    [Arguments("--Migrator:LockTimeout=00:00:05", null)]
    [Arguments("--Migrator:RuntimeRole help", null)]
    public async Task Migrator_AnswersBeforeItTouchesAnything(string arguments, int? exit) =>
        await Assert.That(await HostArguments.AnswerAsync(arguments.Split(' '), HostRole.Migrator, [])).IsEqualTo(exit);

    /// <summary>
    /// What starts a host as it is meant to be is seen by whatever stops this one: a setting that is wrong.
    /// </summary>
    [Test]
    [Arguments("--Api:MaxRequestBodyBytes=0")]
    [Arguments("--Api:MaxRequestBodyBytes", "0")]
    [Arguments("--environment", "Production", "--Api:MaxRequestBodyBytes=0")]
    public async Task Setting_GivenAsAnArgument_IsStillTaken(params string[] args)
    {
        var (exit, output, errors) = await RunAsync("Api", args, app.Settings);

        await Assert.That(exit).IsNotEqualTo(0);
        await Assert.That(output + errors).Contains("MaxRequestBodyBytes").And.DoesNotContain("--Section:Key=value");
    }

    private static async Task<(int Exit, string Output, string Errors)> RunAsync(
        string host,
        string[] args,
        IEnumerable<KeyValuePair<string, string?>> settings
    )
    {
        ProcessStartInfo start = new("dotnet", [Path.Combine(AppContext.BaseDirectory, $"Frappe.{host}.dll"), .. args])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        foreach (var (name, value) in settings)
            start.Environment[name.Replace(":", "__", StringComparison.Ordinal)] = value;

        // Nobody else listens there, should it start after all.
        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        using var process = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var errors = process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            return (process.ExitCode, await output, await errors);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
    }
}
