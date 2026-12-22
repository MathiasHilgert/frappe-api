using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Legal;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.Register;

internal sealed class StartRegistrationHandler(
    IRegistrationRepository registrations,
    ICurrentLegalDocuments documents,
    ICodeAllowance allowance,
    IOncePerRun once,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<StartRegistration, Result<RegistrationResponse>>
{
    public async ValueTask<Result<RegistrationResponse>> Handle(
        StartRegistration command,
        CancellationToken cancellationToken
    )
    {
        // The commit may land and its answer be lost: the registration is there, and running again must not make
        // another with another code, nor judge again what was right when it was made.
        var id = await once.RunAsync(
            nameof(RegistrationId),
            _ => ValueTask.FromResult(RegistrationId.New()),
            cancellationToken
        );
        if (await registrations.GetAsync(id, cancellationToken) is { } landed)
        {
            afterCommit.MeasureAsked(CodePurpose.Registration);
            return RegistrationResponse.Of(landed);
        }

        var registrant = command.Registrant;
        var current = await documents.ListAsync(time.GetUtcNow(), cancellationToken);
        if (
            !IsInForce(current, LegalDocumentKind.Terms, registrant.Terms)
            || !IsInForce(current, LegalDocumentKind.Privacy, registrant.Privacy)
        )
            return LegalErrors.Outdated;

        // Last, so whoever has to correct something does not have to wait to send it again.
        var refused = await once.RunAsync(
            nameof(ICodeAllowance),
            async token => await allowance.TakeAsync(registrant.Email, token),
            cancellationToken
        );
        if (refused is { } wait)
            return CodeErrors.TooSoon(wait);

        var registration = Registration.Start(id, registrant, command.PasswordHash, time.GetUtcNow());
        registrations.Add(registration);
        afterCommit.MeasureAsked(CodePurpose.Registration);
        return RegistrationResponse.Of(registration);
    }

    private static bool IsInForce(
        IReadOnlyList<CurrentLegalDocument> current,
        LegalDocumentKind kind,
        DocumentVersion accepted
    ) => current.Any(document => document.Kind == kind && document.Version == accepted);
}
