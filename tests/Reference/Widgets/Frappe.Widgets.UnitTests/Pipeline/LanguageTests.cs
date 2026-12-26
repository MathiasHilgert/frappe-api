using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Pipeline;

public sealed class LanguageTests
{
    [Test]
    public async Task Language_IsTheOneOfTheCaller_AndOtherwiseTheDefault()
    {
        await using var harness = new PipelineHarness();
        List<Locale> spoken = [];
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>();

        foreach (var locale in new[] { Locale.Create("pt-BR").Value, null })
        {
            await harness.Pipeline.RunAsync(
                invocation with
                {
                    Locale = locale,
                },
                (scope, _) =>
                {
                    spoken.Add(scope.Services.GetRequiredService<ICurrentLocale>().Locale);
                    return ValueTask.FromResult(Result.Success);
                },
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );
        }

        await Assert
            .That(spoken)
            .IsEquivalentTo(
                [Locale.Create("pt-BR").Value, Locale.Create(new LocalizationOptions().Default).Value],
                CollectionOrdering.Matching
            );
    }
}
