using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>How long the answer to something that changed nothing waits for its entry.</summary>
public sealed class AuditRecorderTests
{
    [Test]
    public async Task FailureToComeIn_TakesTheSame_WhateverIsDoneWithIt()
    {
        StoppedClock clock = new();
        await using var dataSource = NpgsqlDataSource.Create("Host=unused");
        var recorder = Recorder(clock, dataSource);

        var recording = recorder.RecordAsync(Notice(AuditNoticeKind.FailedSession), CancellationToken.None).AsTask();
        await clock.Asked.Task;
        var early = recording.IsCompleted;
        clock.Go();

        await Assert.That(early).IsFalse();
        await Assert.That(await recording).IsTrue();
        await Assert.That(clock.Waits).Contains(TimeSpan.FromMilliseconds(50));
    }

    [Test]
    public async Task Refusal_WaitsForItsEntryAndNoMore()
    {
        StoppedClock clock = new();
        await using var dataSource = NpgsqlDataSource.Create("Host=unused");

        var recorded = await Recorder(clock, dataSource)
            .RecordAsync(Notice(AuditNoticeKind.Denied), CancellationToken.None);

        await Assert.That(recorded).IsTrue();
        await Assert.That(clock.Waits).DoesNotContain(TimeSpan.FromMilliseconds(50));
    }

    private static AuditNotice Notice(AuditNoticeKind kind) =>
        new()
        {
            Kind = kind,
            Descriptor = new()
            {
                Kind = TriggerKind.Endpoint,
                Name = "Enter",
                Message = typeof(AuditRecorderTests),
            },
            OperationId = Guid.CreateVersion7(),
            TenantId = null,
            Actor = Actor.Anonymous,
        };

    /// <summary>One whose entries are only counted, so no database is asked.</summary>
    private static AuditRecorder Recorder(TimeProvider clock, NpgsqlDataSource dataSource)
    {
        PersonalDataOptions keys = new() { CurrentKeyId = "k1", LookupKey = Convert.ToBase64String(new byte[32]) };
        keys.Keys["k1"] = Convert.ToBase64String(new byte[32]);
        PersonalDataProtector protector = new(Options.Create(keys));
        AuditWriter writer = new(protector, clock);
        FakeRepetitionStore store = new();
        return new(
            writer,
            new AuditStore(dataSource, writer),
            new AuditRepetitions(
                store,
                store,
                store,
                protector,
                Options.Create(new AuditRepetitionOptions()),
                NullLogger<AuditRepetitions>.Instance
            ),
            clock,
            NullLogger<AuditRecorder>.Instance
        );
    }
}
