using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Erasures.EraseFiles;

/// <summary>
/// The platform empties the tables of the module. What is kept in the store is of nobody else. A business whose files could not
/// be deleted stops no other, and is due again the next time.
/// </summary>
[ExternalEffect]
internal sealed class EraseFilesHandler(ITenantErasures erasures, IPictureStore store)
    : ICommandHandler<EraseFiles, Result>
{
    /// <summary>What the platform calls the files when it says who still keeps something of a tenant.</summary>
    public const string Part = "media_files";

    public async ValueTask<Result> Handle(EraseFiles command, CancellationToken cancellationToken)
    {
        var result = Result.Success;
        foreach (var tenant in await erasures.ListDueAsync(Part, cancellationToken))
        {
            if (await store.DeleteAllOfAsync(tenant, cancellationToken))
                await erasures.AnswerAsync(tenant, Part, cancellationToken);
            else
                result = GalleryErrors.NotErased;
        }

        return result;
    }
}
