using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.KeepProfileTranslations;

/// <summary>
/// The answers of every language of both texts arrive at once, so each one holds the row: they wait for their turn, and
/// none has to be sent again.
/// </summary>
internal sealed class KeepProfileTranslationsHandler(IProfileRepository profiles)
    : ICommandHandler<KeepProfileTranslations, Result>
{
    public async ValueTask<Result> Handle(KeepProfileTranslations command, CancellationToken cancellationToken) =>
        await profiles.HoldAsync(command.BusinessId, cancellationToken) is { } profile
            ? profile.KeepTranslations(command.Text, command.Translations)
            : BusinessErrors.NotFound;
}
