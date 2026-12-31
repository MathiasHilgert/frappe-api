using Frappe.Branches.Application.Options;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Options;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class BranchOptions(BranchesDbContext context) : IBranchOptions
{
    public async Task<StoredOptions> ReadAsync(CancellationToken cancellationToken)
    {
        var types = await OnOffer<BranchType, BranchTypeCode>().ToListAsync(cancellationToken);
        var tags = await OnOffer<Tag, TagCode>().ToListAsync(cancellationToken);
        var moments = await OnOffer<DayMoment, MomentCode>().ToListAsync(cancellationToken);
        var reasons = await OnOffer<ClosingReason, ClosingReasonCode>().ToListAsync(cancellationToken);
        return new(types, tags, moments, reasons);
    }

    public Task<BranchType?> FindTypeAsync(BranchTypeCode code, CancellationToken cancellationToken) =>
        context.Types.AsNoTracking().SingleOrDefaultAsync(type => type.Id == code, cancellationToken);

    public async Task<IReadOnlySet<TagCode>> OfferedAsync(
        IReadOnlyCollection<TagCode> tags,
        CancellationToken cancellationToken
    ) =>
        await context
            .Tags.AsNoTracking()
            .Where(tag => tags.Contains(tag.Id) && !tag.IsRetired)
            .Select(tag => tag.Id)
            .ToHashSetAsync(cancellationToken);

    private IQueryable<TOption> OnOffer<TOption, TCode>()
        where TOption : Option<TCode>
        where TCode : struct, IEquatable<TCode> =>
        context.Set<TOption>().AsNoTracking().Where(option => !option.IsRetired).OrderBy(option => option.Position);
}
