using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;

namespace Frappe.Translations.Application.Balance.CheckBalance;

/// <summary>It only looks: one that does not answer is seen by its own alerts, and is asked again the next hour.</summary>
[ExternalEffect]
internal sealed class CheckBalanceHandler(ITranslationProvider provider) : ICommandHandler<CheckBalance, Result>
{
    public async ValueTask<Result> Handle(CheckBalance command, CancellationToken cancellationToken)
    {
        if (await provider.UsedAsync(cancellationToken) is { } share)
            TranslationsTelemetry.Used(share);

        return Result.Success;
    }
}
