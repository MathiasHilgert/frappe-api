using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.GetDescription;

internal sealed class GetDescriptionHandler(IBranchReader branches, IKnownLanguages languages)
    : IQueryHandler<GetDescription, Result<BranchDescriptionResponse>>
{
    public async ValueTask<Result<BranchDescriptionResponse>> Handle(
        GetDescription query,
        CancellationToken cancellationToken
    )
    {
        if (await branches.FindProfileAsync(query.BranchId, cancellationToken) is not { } profile)
            return BranchErrors.NotFound(query.BranchId);

        return profile.Description is { } text
            ? BranchDescriptionResponse.Of(text, languages.Read, profile.Version)
            : BranchErrors.NoDescription;
    }
}
