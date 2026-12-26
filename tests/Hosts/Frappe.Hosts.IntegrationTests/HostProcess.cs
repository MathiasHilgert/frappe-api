using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Frappe.Platform.Testing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A host in a process of its own, as its container runs it. Only so is it seen that the process ends: a thread somebody
/// left behind keeps it alive after the host is done.
/// </summary>
internal sealed class HostProcess : IDisposable
{
    private const string Listening = "Now listening on: ";

    private readonly ConcurrentQueue<string> _output = new();
    private readonly Process _process;

    /// <summary>Starts it.</summary>
    /// <param name="host">A type of the host, which says what to run.</param>
    /// <param name="settings">The configuration of the host, as it is written in a file.</param>
    public HostProcess(Type host, IEnumerable<KeyValuePair<string, string?>> settings)
    {
        ProcessStartInfo start = new("dotnet", [host.Assembly.Location])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        foreach (var (key, value) in settings)
            start.Environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;

        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        _process = new Process { StartInfo = start };
        _process.OutputDataReceived += (_, line) => _output.Enqueue(line.Data ?? string.Empty);
        _process.ErrorDataReceived += (_, line) => _output.Enqueue(line.Data ?? string.Empty);
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>What it wrote, to be read when a test fails.</summary>
    public string Output => string.Join('\n', _output);

    /// <summary>Waits until it started.</summary>
    /// <returns>The port it listens on.</returns>
    public async Task<int> StartedAsync()
    {
        await SaysAsync("Application started");
        var address = _output.First(line => line.Contains(Listening, StringComparison.Ordinal));
        return new Uri(address[(address.IndexOf(Listening, StringComparison.Ordinal) + Listening.Length)..]).Port;
    }

    /// <summary>Waits until it writes something.</summary>
    public Task SaysAsync(string text) =>
        FrappeApp.WaitUntilAsync(
            () =>
                _process.HasExited
                    ? throw new InvalidOperationException($"The host ended before it said '{text}':\n{Output}")
                    : Task.FromResult(Output.Contains(text, StringComparison.Ordinal)),
            $"the host said '{text}'",
            TimeSpan.FromSeconds(60)
        );

    /// <summary>Tells it to stop as a container does.</summary>
    /// <returns>Its exit code, or <see langword="null"/> when it is still there after that time.</returns>
    public async Task<int?> StopAsync(TimeSpan patience)
    {
        using var kill = Process.Start("kill", ["-TERM", _process.Id.ToString(CultureInfo.InvariantCulture)]);
        using CancellationTokenSource deadline = new(patience);
        try
        {
            await _process.WaitForExitAsync(deadline.Token);
            return _process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (!_process.HasExited)
            _process.Kill();

        _process.Dispose();
    }
}
