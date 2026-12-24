using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals;

/// <summary>Brings the copies outside up to the last seal.</summary>
internal sealed class SealCopier(IAuditSeals seals, ISealCopies copies)
{
    private const int PageSize = 100;

    /// <summary>Copies every seal after the last one that has a copy, in order.</summary>
    public async Task<Result> CopyAsync(long last, CancellationToken cancellationToken)
    {
        var first = last;
        while (first > 1 && await copies.FindAsync(first - 1, cancellationToken) is null)
            first--;

        while (first <= last)
        {
            var page = await seals.ListAsync(first, PageSize, cancellationToken);
            foreach (var seal in page)
            {
                if (!await copies.KeepAsync(seal, cancellationToken))
                    return SealErrors.CopyDiffers(seal.Run);
            }

            if (page.Count == 0)
                break;

            first = page[^1].Run + 1;
        }

        return Result.Success;
    }

    /// <summary>
    /// The last of the seals the database does not have, and there are copies of; none when it has them all. Whatever this key
    /// did not sign is no copy: whoever can write in the store would have the audit started again with it.
    /// </summary>
    public async Task<AuditSeal?> FindLostAsync(long last, CancellationToken cancellationToken)
    {
        AuditSeal? lost = null;
        while (await copies.FindAsync(last + 1, cancellationToken) is { } copy && seals.IsSigned(copy))
            (lost, last) = (copy, copy.Run);

        return lost;
    }
}
