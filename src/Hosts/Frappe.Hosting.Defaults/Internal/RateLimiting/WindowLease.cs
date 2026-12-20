using System.Threading.RateLimiting;

namespace Frappe.Hosting.Defaults.Internal.RateLimiting;

/// <summary>The answer of a shared window, in the shape the rate limiter of the framework hands on.</summary>
internal sealed class WindowLease(bool isAcquired, TimeSpan retryAfter) : RateLimitLease
{
    public static WindowLease Taken { get; } = new(isAcquired: true, TimeSpan.Zero);

    /// <summary>Told to whoever asks without waiting: the answer comes from the store, so ask again and wait for it.</summary>
    public static WindowLease AskAgain { get; } = new(isAcquired: false, TimeSpan.Zero);

    public override bool IsAcquired => isAcquired;

    public override IEnumerable<string> MetadataNames => isAcquired ? [] : [MetadataName.RetryAfter.Name];

    public override bool TryGetMetadata(string metadataName, out object? metadata)
    {
        var isRetryAfter =
            !isAcquired && string.Equals(metadataName, MetadataName.RetryAfter.Name, StringComparison.Ordinal);
        metadata = isRetryAfter ? retryAfter : null;
        return isRetryAfter;
    }
}
