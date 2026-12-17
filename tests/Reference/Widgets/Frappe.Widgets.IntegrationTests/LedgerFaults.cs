using System.Collections.Concurrent;

namespace Frappe.Widgets.IntegrationTests;

internal sealed class LedgerFaults
{
    private readonly ConcurrentDictionary<TenantId, int> _left = new();

    public void FailNext(TenantId tenant, int times) => _left[tenant] = times;

    public bool ShouldFail(TenantId tenant)
    {
        while (_left.TryGetValue(tenant, out var left) && left > 0)
        {
            if (_left.TryUpdate(tenant, left - 1, left))
                return true;
        }

        return false;
    }
}
