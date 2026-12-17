using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Widgets.IntegrationTests.Notifications;

/// <summary>Kills the work on one recipient right after the provider took the email, and counts the attempts.</summary>
internal sealed class ChannelCrashes
{
    private readonly ConcurrentDictionary<Recipient, int> _left = new();
    private readonly ConcurrentDictionary<Recipient, int> _attempts = new();

    public void CrashNext(Recipient recipient) => _left[recipient] = 1;

    public int Attempts(Recipient recipient) => _attempts.GetValueOrDefault(recipient);

    public void AfterAnswer(Recipient recipient)
    {
        _attempts.AddOrUpdate(recipient, 1, (_, attempts) => attempts + 1);
        if (_left.TryRemove(recipient, out _))
            throw new SimulatedCrashException("Simulated crash after the provider took the email.");
    }
}
