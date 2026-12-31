using Frappe.Businesses.Application.Types.ListBusinessTypes;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>What another module does: it asks in the middle of the work of a business.</summary>
internal static class FacadeSteps
{
    public static async Task<T> AskAsync<T>(
        this BusinessesApp app,
        Guid business,
        Func<IBusinessesFacade, CancellationToken, ValueTask<T>> ask
    )
    {
        // Any work that everybody may do: what matters is what is asked in the middle of it.
        T? answer = default;
        await app.ClientFor(new(business))
            .RunAsync<
                ListBusinessTypes,
                IQueryHandler<ListBusinessTypes, Result<OffsetPage<BusinessTypeSummary>>>,
                Result
            >(
                async (services, token) =>
                {
                    answer = await ask(services.GetRequiredService<IBusinessesFacade>(), token);
                    return Result.Success;
                }
            );
        return answer!;
    }
}
