using Frappe.Businesses.Application.Profiles.GetProfileText;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

internal sealed class GetProfileTextQueryService(BusinessesDbContext context) : IGetProfileTextQueryService
{
    public Task<StoredText?> FindAsync(BusinessId business, ProfileText text, CancellationToken cancellationToken)
    {
        var profiles = context.Profiles.AsNoTracking().Where(profile => profile.Id == business);
        var stored =
            text is ProfileText.Phrase
                ? profiles.Select(profile => new StoredText(profile.Phrase, profile.Version))
                : profiles.Select(profile => new StoredText(profile.Description, profile.Version));
        return stored.SingleOrDefaultAsync(cancellationToken);
    }
}
