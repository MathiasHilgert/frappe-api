namespace Frappe.Hosting.Defaults;

/// <summary>
/// The container health check. The runtime image has no shell and no HTTP client, so the host binary probes its
/// own running instance: <c>dotnet Frappe.Api.dll --probe</c> exits with 0 when readiness answers 200.
/// </summary>
public static class HealthProbe
{
    public const string Argument = "--probe";

    /// <summary>
    /// How long the host is given to answer: longer than any check of a dependency takes, and shorter than what the
    /// container gives the probe.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <summary>Probes and exits when the process was started as a probe; otherwise returns at once.</summary>
    public static async Task RunIfRequestedAsync(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (!args.Contains(Argument, StringComparer.Ordinal))
            return;

        Environment.Exit(await ProbeAsync(Port()) ? 0 : 1);
    }

    /// <summary>Whether the host listening on <paramref name="port"/> of this machine is ready.</summary>
    public static async Task<bool> ProbeAsync(int port)
    {
        using var handler = new SocketsHttpHandler { ConnectTimeout = Timeout };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri($"http://127.0.0.1:{port}{HealthPaths.Ready}")
        );
        using var deadline = new CancellationTokenSource(Timeout);
        try
        {
            using var response = await invoker.SendAsync(request, deadline.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    private static int Port() =>
        int.TryParse(
            Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS"),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var port
        )
            ? port
            : 8080;
}
