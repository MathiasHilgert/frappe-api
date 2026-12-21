using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Profile.GetProfile;

internal sealed class GetProfileHandler(IGetProfileQueryService profiles, ICurrentPrincipal caller, TimeProvider time)
    : IQueryHandler<GetProfile, Result<ProfileResponse>>
{
    public async ValueTask<Result<ProfileResponse>> Handle(GetProfile query, CancellationToken cancellationToken) =>
        await profiles.GetAsync(caller.Subject(), time.GetUtcNow(), cancellationToken) is { } profile
            ? profile
            : AccountErrors.NotFound;
}
