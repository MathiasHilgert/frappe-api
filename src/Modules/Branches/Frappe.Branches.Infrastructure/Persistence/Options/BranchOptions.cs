using Frappe.Branches.Application.Options;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Options;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class BranchOptions(BranchesDbContext context) : IBranchOptions
{
    public async Task<StoredOptions> ReadAsync(CancellationToken cancellationToken)
    {
        var types = await InOrder<BranchType, BranchTypeCode>().ToListAsync(cancellationToken);
        var groups = await InOrder<TagGroup, TagGroupCode>().ToListAsync(cancellationToken);
        var tags = await InOrder<Tag, TagCode>().ToListAsync(cancellationToken);
        var moments = await InOrder<DayMoment, MomentCode>().ToListAsync(cancellationToken);
        var reasons = await InOrder<ClosingReason, ClosingReasonCode>().ToListAsync(cancellationToken);
        return new(types, groups, tags, moments, reasons);
    }

    public Task<BranchType?> FindTypeAsync(BranchTypeCode code, CancellationToken cancellationToken) =>
        context.Types.AsNoTracking().SingleOrDefaultAsync(type => type.Id == code, cancellationToken);

    public Task<ClosingReason?> FindReasonAsync(ClosingReasonCode code, CancellationToken cancellationToken) =>
        context.Reasons.AsNoTracking().SingleOrDefaultAsync(reason => reason.Id == code, cancellationToken);

    public async Task<IReadOnlySet<TagCode>> OfferedAsync(
        IReadOnlyCollection<TagCode> tags,
        CancellationToken cancellationToken
    ) =>
        await context
            .Tags.AsNoTracking()
            .Where(tag => tags.Contains(tag.Id) && !tag.IsRetired)
            .Select(tag => tag.Id)
            .ToHashSetAsync(cancellationToken);

    public async Task<IReadOnlySet<MomentCode>> OfferedAsync(
        IReadOnlyCollection<MomentCode> moments,
        CancellationToken cancellationToken
    ) =>
        await context
            .Moments.AsNoTracking()
            .Where(moment => moments.Contains(moment.Id) && !moment.IsRetired)
            .Select(moment => moment.Id)
            .ToHashSetAsync(cancellationToken);

    private IQueryable<TOption> InOrder<TOption, TCode>()
        where TOption : Option<TCode>
        where TCode : struct, IEquatable<TCode> =>
        context.Set<TOption>().AsNoTracking().OrderBy(option => option.Position);
}
