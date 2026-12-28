using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Statements;

/// <summary>What each route asks the database is a number that a test holds, and what it asks goes through an index.</summary>
[ClassDataSource<CrowdedApp>(Shared = SharedType.PerClass)]
public sealed class BusinessStatementTests(CrowdedApp app)
{
    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task Creating_AsksNoMoreThanItSays()
    {
        using var client = app.Person(_person);
        await client.JsonAsync("v1/business-types");
        await app.NewBusinessAsync(_person);
        using var recorder = new StatementRecorder();

        using var response = await client.CreateAsync(BusinessSteps.Named("Noche"));

        // Whether it was made before, the turn of the person, what they have by then, and the save.
        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(4);
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Reading_BringsTheWholeBusinessAtOnce()
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var recorder = new StatementRecorder();

        await client.JsonAsync($"v1/businesses/{business}");

        // Whether they may enter was asked before, by the platform, on a connection of its own.
        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    [Test]
    public async Task Listing_ReadsOnce_WhateverThereIs()
    {
        for (var made = 0; made < 3; made++)
            await app.NewBusinessAsync(_person);

        using var client = app.Person(_person);
        var first = await client.JsonAsync("v1/businesses?limit=1");
        using var recorder = new StatementRecorder();

        await client.JsonAsync($"v1/businesses?limit=1&cursor={first.GetProperty("nextCursor").GetString()}");

        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    private async Task AssertIsIndexedAsync(IEnumerable<Statement> statements)
    {
        TenantId tenant = new(Guid.CreateVersion7());
        foreach (var statement in statements)
        {
            var reads = await app.ReadsOfAsync(tenant, statement);
            await Assert.That(reads).IsNotEmpty();
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
        }
    }
}
