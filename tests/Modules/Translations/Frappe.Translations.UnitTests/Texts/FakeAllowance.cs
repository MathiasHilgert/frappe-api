using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;

namespace Frappe.Translations.UnitTests.Texts;

/// <summary>Lets through as many calls as it is told, and says how long to wait for the rest.</summary>
internal sealed class FakeAllowance : ICallAllowance
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(12);

    private int _left = int.MaxValue;

    public Haste? Last { get; private set; }

    public void Leave(int calls) => _left = calls;

    public ValueTask<TimeSpan?> TakeAsync(Haste haste, CancellationToken cancellationToken)
    {
        Last = haste;
        return ValueTask.FromResult<TimeSpan?>(Interlocked.Decrement(ref _left) >= 0 ? null : Wait);
    }
}
