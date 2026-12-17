using System.Net;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;
using Microsoft.Extensions.Options;

namespace Frappe.Widgets.Infrastructure.Calibrator;

/// <summary>
/// Both the idempotency key and the external reference derive from the attempt's id, so a repeated call is the same
/// call. A resumed one first asks the provider what it remembers.
/// </summary>
internal sealed class CalibratorGateway(HttpClient client, IOptions<CalibratorOptions> options) : ICalibrationGateway
{
    public const string ApiKeyHeader = "Calibrator-Api-Key";
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string Done = "done";
    public const string Refused = "refused";
    public const string Undone = "undone";

    public async Task<CalibrationOutcome> CalibrateAsync(CalibrationCall call, CancellationToken cancellationToken)
    {
        var reference = ReferenceOf(call);
        var job = call.Resume ? await FindAsync(reference, cancellationToken) : null;
        job ??= await PostAsync("jobs", reference, new { reference, widget = call.WidgetId.Value }, cancellationToken);
        return job.Status switch
        {
            Done or Undone => CalibrationOutcome.Completed,
            Refused => CalibrationOutcome.Rejected,
            _ => throw new InvalidOperationException(
                $"The calibrator answered with the unknown status '{job.Status}'."
            ),
        };
    }

    public async Task RevertAsync(CalibrationCall call, CancellationToken cancellationToken)
    {
        var reference = ReferenceOf(call);
        if (call.Resume && await FindAsync(reference, cancellationToken) is { Status: Undone })
            return;

        _ = await PostAsync($"jobs/{reference}/undo", $"{reference}:undo", new { reference }, cancellationToken);
    }

    private static string ReferenceOf(CalibrationCall call) => call.CalibrationId.Value.ToString("D");

    private static async Task<CalibratorJob> ReadAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CalibratorJob>(cancellationToken)
            ?? throw new InvalidOperationException("The calibrator answered with an empty body.");
    }

    private async Task<CalibratorJob?> FindAsync(string reference, CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get, $"jobs/{reference}");
        using var response = await client.SendAsync(request, cancellationToken);
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync(response, cancellationToken);
    }

    private async Task<CalibratorJob> PostAsync(
        string path,
        string idempotencyKey,
        object body,
        CancellationToken cancellationToken
    )
    {
        using var request = Request(HttpMethod.Post, path);
        request.Headers.Add(IdempotencyHeader, idempotencyKey);
        request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, cancellationToken);
        return await ReadAsync(response, cancellationToken);
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Add(ApiKeyHeader, options.Value.ApiKey);
        return request;
    }
}
