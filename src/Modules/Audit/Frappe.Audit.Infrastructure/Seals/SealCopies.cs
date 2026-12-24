using System.Globalization;
using System.Text.Json;
using Frappe.Audit.Application.Ports;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Blobs;
using Microsoft.Extensions.Options;

namespace Frappe.Audit.Infrastructure.Seals;

/// <summary>
/// Keeps each seal as a file of its own, <c>platform/audit/seals/0000000042.json</c>, with its text exactly as it was signed:
/// <c>jq -j .text</c> gives what <c>openssl</c> checks.
/// </summary>
internal sealed class SealCopies(IRecordStore records, IOptions<SealCopyOptions> options) : ISealCopies
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public ValueTask<bool> KeepAsync(AuditSeal seal, CancellationToken cancellationToken) =>
        records.KeepAsync(
            options.Value.Bucket,
            NameOf(seal.Run),
            JsonSerializer.Serialize(new Copy(seal.Text, seal.Signature), Json),
            cancellationToken
        );

    public async ValueTask<AuditSeal?> FindAsync(long run, CancellationToken cancellationToken)
    {
        if (await records.ReadAsync(options.Value.Bucket, NameOf(run), cancellationToken) is not { } text)
            return null;

        try
        {
            var copy = JsonSerializer.Deserialize<Copy>(text, Json);
            return new(run, copy?.Text ?? string.Empty, copy?.Signature ?? string.Empty, Reaches: null);
        }
        catch (JsonException)
        {
            // Something is there with its name, and it is no seal: it says something else, whatever it is.
            return new(run, text, string.Empty, Reaches: null);
        }
    }

    private static BlobName NameOf(long run) =>
        BlobName.Of("audit", "seals", run.ToString("D10", CultureInfo.InvariantCulture) + ".json");

    private sealed record Copy(string Text, string Signature);
}
