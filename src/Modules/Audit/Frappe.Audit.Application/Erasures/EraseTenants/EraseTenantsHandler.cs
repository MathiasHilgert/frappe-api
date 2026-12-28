using Frappe.Audit.Domain;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Command = Frappe.Audit.Application.Erasures.EraseActor.EraseActor;

namespace Frappe.Audit.Application.Erasures.EraseTenants;

/// <summary>
/// Each one is erased as a person is, by an erasure of its own that is signed: its seals go on holding. One that could not be
/// emptied whole stops no other, and is due again the next time.
/// </summary>
[ExternalEffect]
internal sealed class EraseTenantsHandler(ITenantErasures erasures, ICommandHandler<Command, Result<long>> erase)
    : ICommandHandler<EraseTenants, Result>
{
    /// <summary>What the platform calls the audit when it says who still keeps something of a tenant.</summary>
    public const string Part = "audit_log";

    public async ValueTask<Result> Handle(EraseTenants command, CancellationToken cancellationToken)
    {
        var result = Result.Success;
        foreach (var tenant in await erasures.ListDueAsync(Part, cancellationToken))
        {
            var actor = ActorReference.OfTenant(tenant);
            var erased = await erase.Handle(
                new(AuditKey.Create(actor.Type).Value, AuditKey.Create(actor.Id).Value),
                cancellationToken
            );
            if (erased.IsSuccess)
                await erasures.AnswerAsync(tenant, Part, cancellationToken);
            else
                result = erased.Error;
        }

        return result;
    }
}
