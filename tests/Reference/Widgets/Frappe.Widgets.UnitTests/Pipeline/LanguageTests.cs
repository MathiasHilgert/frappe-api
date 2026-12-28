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

    /// <summary>A tenant is born in the run, which began when nobody could look its language up.</summary>
    [Test]
    [Arguments(LocaleDefaults.System | LocaleDefaults.Reader, "en", "en-GB")]
    [Arguments(LocaleDefaults.System, "en", "pt-BR")]
    [Arguments(LocaleDefaults.None, "fr", "pt-BR")]
    public async Task RunATenantIsBornIn_GoesOnInItsLanguage_ExceptWhatTheCallerAskedFor(
        LocaleDefaults defaults,
        string system,
        string reader
    )
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Locale = Locale.Create("fr").Value,
            Reader = Locale.Create("pt-BR").Value,
            TakenByDefault = defaults,
        };
        ICurrentLocale? spoken = null;

        await harness.Pipeline.RunAsync(
            invocation,
            (scope, _) =>
            {
                scope.Services.GetRequiredService<INewTenantLocale>().Settle(Locale.Create("en-GB").Value);
                spoken = scope.Services.GetRequiredService<ICurrentLocale>();
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(spoken!.Locale.Value).IsEqualTo(system);
        await Assert.That(spoken.Reader.Value).IsEqualTo(reader);
    }
}
