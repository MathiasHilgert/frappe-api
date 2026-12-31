using Frappe.Cli.Alerts;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Cli.IntegrationTests;

/// <summary>A module declares its alerts next to its metrics, and the generator gathers them in its group.</summary>
public sealed class ModuleAlertTests
{
    private const string Summary = "Orders of {{ $labels.frappe_orders_kitchen }} wait.";

    [Test]
    public async Task CounterThatGrows_IsWatchedByItsPrometheusName_AndItsFirstIncreaseCounts()
    {
        var alert = ModuleAlert.Of(
            "orders",
            new AlertAttribute("FrappeOrdersLate", Summary)
            {
                Grows = "frappe.orders.late",
                By = ["frappe.orders.kitchen"],
                Window = "1h",
                Severity = AlertSeverity.Page,
            }
        );

        await Assert
            .That(alert.Rule.Expression)
            .IsEqualTo(AlertRules.Grew("frappe_orders_late_total", "frappe_orders_kitchen", "1h"));
        await Assert.That(alert.Rule.Severity).IsEqualTo(AlertRules.Page);
        await Assert.That(alert.Rule.For).IsEqualTo("0m");
        await Assert.That(alert.Module).IsEqualTo("orders");
    }

    [Test]
    public async Task Expression_GoesOutAsItIsWritten()
    {
        var alert = ModuleAlert.Of(
            "orders",
            new AlertAttribute("FrappeOrdersQueue", Summary)
            {
                Expression = " frappe_orders_waiting > 100 ",
                For = "5m",
            }
        );

        await Assert.That(alert.Rule.Expression).IsEqualTo("frappe_orders_waiting > 100");
        await Assert.That(alert.Rule.For).IsEqualTo("5m");
        await Assert.That(alert.Rule.Severity).IsEqualTo(AlertRules.Ticket);
    }

    [Test]
    public async Task ModuleAlerts_AreWrittenInAGroupOfTheirModule_AfterThePlatforms()
    {
        var late = new AlertAttribute("FrappeOrdersLate", Summary) { Grows = "frappe.orders.late" };
        var near = new AlertAttribute("FrappeGeoNear", Summary) { Grows = "frappe.geo.near" };

        var rules = AlertRules.Write([], [ModuleAlert.Of("geo", near), ModuleAlert.Of("orders", late)]);

        var baseline = rules.IndexOf("- name: frappe-baseline", StringComparison.Ordinal);
        var geo = rules.IndexOf("- name: frappe-geo", StringComparison.Ordinal);
        var orders = rules.IndexOf("- name: frappe-orders", StringComparison.Ordinal);
        await Assert.That(baseline).IsGreaterThanOrEqualTo(0);
        await Assert.That(geo).IsGreaterThan(baseline);
        await Assert.That(orders).IsGreaterThan(geo);
        await Assert.That(rules.IndexOf("FrappeGeoNear", StringComparison.Ordinal)).IsBetween(geo, orders);
        await Assert.That(rules.IndexOf("FrappeOrdersLate", StringComparison.Ordinal)).IsGreaterThan(orders);
    }

    [Test]
    [Arguments("FrappeGeoLate")]
    [Arguments("OrdersLate")]
    [Arguments("FrappeOrders_Late")]
    [Arguments("FrappeOrders")]
    [Arguments("FrappeOrdersheetLate")]
    [Arguments("FRAPPEOrdersLate")]
    public async Task NameThatDoesNotSayWhoseTheAlertIs_IsRefused(string name)
    {
        var failure = await Assert
            .That(() => ModuleAlert.Of("orders", new AlertAttribute(name, Summary) { Grows = "frappe.orders.late" }))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("FrappeOrders");
    }

    [Test]
    [Arguments(null, null)]
    [Arguments(null, "  ")]
    [Arguments("", null)]
    [Arguments("  ", null)]
    [Arguments("frappe.orders.late", "up == 0")]
    public async Task AlertThatWatchesNothing_OrTwoThings_IsRefused(string? grows, string? expression) =>
        await Assert
            .That(() =>
                ModuleAlert.Of(
                    "orders",
                    new AlertAttribute("FrappeOrdersLate", Summary) { Grows = grows, Expression = expression }
                )
            )
            .Throws<InvalidOperationException>();

    [Test]
    [Arguments("soon", "15m", Summary)]
    [Arguments("0m", "an hour", Summary)]
    [Arguments("0m", "15m", "It said \"no\".")]
    [Arguments("0m", "15m", @"C:\data is full.")]
    public async Task TimeOrSummary_TheRulesFileCannotCarry_IsRefused(string wait, string window, string summary) =>
        await Assert
            .That(() =>
                ModuleAlert.Of(
                    "orders",
                    new AlertAttribute("FrappeOrdersLate", summary)
                    {
                        Grows = "frappe.orders.late",
                        For = wait,
                        Window = window,
                    }
                )
            )
            .Throws<InvalidOperationException>();

    [Test]
    public async Task ModuleNamedInLowerCase_NamesItsAlertWithItsWordsApart()
    {
        var alert = ModuleAlert.Of(
            "giftcards",
            new AlertAttribute("FrappeGiftCardsLate", Summary) { Grows = "frappe.giftcards.late" }
        );

        await Assert.That(alert.Rule.Name).IsEqualTo("FrappeGiftCardsLate");
    }

    [Test]
    [Arguments("orders", "FrappeOrdersLate")]
    [Arguments("job", "FrappeJobFailed")]
    [Arguments("latency", "FrappeLatencyBurn")]
    [Arguments("availability", "FrappeAvailabilityBurn")]
    public async Task AlertNamedAsAnother_OfAModuleOrOfThePlatform_IsRefused(string module, string name)
    {
        var late = new AlertAttribute("FrappeOrdersLate", Summary) { Grows = "frappe.orders.late" };
        var again = new AlertAttribute(name, Summary) { Expression = "up == 0" };

        var failure = await Assert
            .That(() => AlertRules.Write([], [ModuleAlert.Of("orders", late), ModuleAlert.Of(module, again)]))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(name);
    }

    [Test]
    public async Task ModuleAlerts_ComeAfterTheObjectives()
    {
        var late = new AlertAttribute("FrappeOrdersLate", Summary) { Grows = "frappe.orders.late" };

        var rules = AlertRules.Write(
            [Objective.Of("orders", "PlaceOrder", new SloAttribute { Availability = 99 })],
            [ModuleAlert.Of("orders", late)]
        );

        await Assert
            .That(rules.IndexOf("- name: frappe-orders", StringComparison.Ordinal))
            .IsGreaterThan(rules.IndexOf("- name: frappe-slo", StringComparison.Ordinal));
    }

    [Test]
    public async Task EveryModule_GivesItsAlerts_FromWhicheverOfItsProjectsDeclaresThem_InOrder()
    {
        var alerts = ModuleAlert.Of(AllModules.Descriptors);

        string[] names = [.. alerts.Select(alert => $"{alert.Module}:{alert.Rule.Name}")];
        await Assert
            .That(names)
            .IsEquivalentTo([
                "audit:FrappeAuditLate",
                "audit:FrappeAuditSealBroken",
                "audit:FrappeAuditUnsealed",
                "audit:FrappeAuditUnverified",
                "branches:FrappeBranchesJobsStopped",
                "branches:FrappeBranchesOddClosures",
                "businesses:FrappeBusinessesInvitationsIgnored",
                "businesses:FrappeBusinessesOddCreation",
                "businesses:FrappeBusinessesOwnershipUnreadable",
                "geo:FrappeGeoAddressCapNear",
                "identity:FrappeIdentityCodesUnused",
                "identity:FrappeIdentityLeakCheckDown",
                "identity:FrappeIdentitySignInFailuresRise",
                "media:FrappeMediaPicturesFailing",
                "translations:FrappeTranslationsBalanceLow",
                "translations:FrappeTranslationsSpendUnusual",
                "translations:FrappeTranslationsStuck",
                "widgets:FrappeWidgetsCancellationUnconfirmed",
                "widgets:FrappeWidgetsHeartbeatStopped",
            ]);
        await Assert.That(names).IsInOrder();
    }
}
