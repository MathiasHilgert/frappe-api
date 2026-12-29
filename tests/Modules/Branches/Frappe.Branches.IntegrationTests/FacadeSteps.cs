using Frappe.Branches.Application.Options.ListBranchOptions;
using Frappe.Branches.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Branches.IntegrationTests;

/// <summary>What another module does: it asks in the middle of the work of a business.</summary>
internal static class FacadeSteps
{
    public static async Task<T> AskAsync<T>(
        this BranchesApp app,
        TenantId business,
        Func<IBranchesFacade, CancellationToken, ValueTask<T>> ask
    )
    {
        // Any work that everybody may do: what matters is what is asked in the middle of it.
        T? answer = default;
        await app.ClientFor(business)
            .RunAsync<ListBranchOptions, IQueryHandler<ListBranchOptions, Result<BranchOptionsResponse>>, Result>(
                async (services, token) =>
                {
                    answer = await ask(services.GetRequiredService<IBranchesFacade>(), token);
                    return Result.Success;
                }
            );
        return answer!;
    }
}
