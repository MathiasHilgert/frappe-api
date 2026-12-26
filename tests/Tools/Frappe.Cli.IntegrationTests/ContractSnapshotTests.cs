using Frappe.Cli.Alerts;
using Frappe.Cli.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Cli.IntegrationTests;

/// <summary>What others depend on, compared with the committed snapshots: a change is a diff someone approves.</summary>
public sealed class ContractSnapshotTests
{
    [Test]
    public Task MessageSchemas_MatchTheCommittedSnapshot() =>
        VerifyAsync(ContractDocument.Write(ContractDocument.Messages(AllModules.Descriptors)), "messages", "json");

    [Test]
    public Task Subjects_MatchTheCommittedSnapshot() =>
        VerifyAsync(Lines(ContractDocument.Subjects(AllModules.Descriptors)), "subjects", "txt");

    [Test]
    public async Task Permissions_MatchTheCommittedSnapshot()
    {
        await using var services = new ServiceCollection()
            .AddModules(new ConfigurationBuilder().Build(), AllModules.List)
            .BuildServiceProvider();

        var names = services.GetRequiredService<IPermissionCatalog>().Permissions.Select(permission => permission.Name);

        await VerifyAsync(Lines(names), "permissions", "txt");
    }

    [Test]
    public Task Metrics_MatchTheCommittedSnapshot() =>
        VerifyAsync(
            Lines(
                ContractDocument
                    .Metrics(AllModules.Descriptors)
                    .Concat(MadeMetrics.Described())
                    .Order(StringComparer.Ordinal)
            ),
            "metrics",
            "txt"
        );

    [Test]
    public Task AlertRules_MatchTheCommittedSnapshot() =>
        VerifyAsync(
            AlertRules.Write(Objective.Of(AllModules.Descriptors), ModuleAlert.Of(AllModules.Descriptors)),
            "alerts",
            "yaml"
        );

    [Test]
    public async Task ActionsOfTheAudit_MatchTheCommittedSnapshot_AndAreEachOfOneOperation()
    {
        var actions = AuditDocument.Actions(AllModules.Descriptors).ToArray();

        await Assert.That(actions.Select(NameOf).Distinct(StringComparer.Ordinal).Count()).IsEqualTo(actions.Length);
        await VerifyAsync(Lines(actions), "actions", "txt");
    }

    [Test]
    public Task WhatTheAuditKeeps_MatchesTheCommittedSnapshot() =>
        VerifyAsync(Lines(AuditDocument.Lines(AllModules.Descriptors)), "audit", "txt");

    /// <summary>What comes before what it is taken for.</summary>
    private static string NameOf(string action) => action[..action.IndexOf(':', StringComparison.Ordinal)];

    private static string Lines(IEnumerable<string> lines) => string.Join('\n', lines) + "\n";

    private static async Task VerifyAsync(string text, string name, string extension) =>
        await Verify(text, extension).UseDirectory("Snapshots").UseFileName(name);
}
