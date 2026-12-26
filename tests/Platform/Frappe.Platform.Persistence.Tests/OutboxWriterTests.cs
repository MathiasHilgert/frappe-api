using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Messaging;
using Npgsql;

namespace Frappe.Platform.Persistence.Tests;

public sealed class OutboxWriterTests
{
    [Test]
    public async Task MessagesOfOneModule_LeaveInOneStatement_AndTheNoticeAfterThem()
    {
        await using var batch = new NpgsqlBatch();

        OutboxWriter.Add(batch, [.. Enumerable.Range(1, 500).Select(_ => Entry("orders"))]);

        await Assert.That(batch.BatchCommands.Count).IsEqualTo(2);
        await Assert.That(batch.BatchCommands[0].CommandText).Contains("\"orders\".\"outbox_messages\"");
        await Assert.That(batch.BatchCommands[1].CommandText).Contains("pg_notify");
    }

    [Test]
    public async Task EachModule_HasItsOwnTable()
    {
        await using var batch = new NpgsqlBatch();

        OutboxWriter.Add(batch, [Entry("orders"), Entry("stock"), Entry("orders")]);

        await Assert.That(batch.BatchCommands.Count).IsEqualTo(3);
    }

    /// <summary>A statement holds every payload it inserts, so it does not grow for ever.</summary>
    [Test]
    public async Task VeryManyMessages_LeaveInSeveralStatements()
    {
        await using var batch = new NpgsqlBatch();

        OutboxWriter.Add(
            batch,
            [.. Enumerable.Range(1, (2 * OutboxWriter.MostTogether) + 1).Select(_ => Entry("orders"))]
        );

        await Assert.That(batch.BatchCommands.Count).IsEqualTo(4);
    }

    [Test]
    public async Task NoMessage_IsNoStatement()
    {
        await using var batch = new NpgsqlBatch();

        OutboxWriter.Add(batch, []);

        await Assert.That(batch.BatchCommands.Count).IsEqualTo(0);
    }

    private static OutboxEntry Entry(string module) =>
        new(
            module,
            new()
            {
                Id = Guid.CreateVersion7().ToString("D"),
                Source = $"frappe.{module}",
                Type = $"frappe.{module}.something",
                Time = DateTimeOffset.UnixEpoch,
                TenantId = new TenantId(Guid.CreateVersion7()),
                CorrelationId = "correlation",
            },
            "{}"
        );
}
