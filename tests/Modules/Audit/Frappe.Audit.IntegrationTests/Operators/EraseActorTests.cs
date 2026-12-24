using Frappe.Audit.IntegrationTests.Entries;

namespace Frappe.Audit.IntegrationTests.Operators;

[ClassDataSource<AuditApp>(Shared = SharedType.PerTestSession)]
public sealed class EraseActorTests(AuditApp app)
{
    [Test]
    public async Task Person_LeavesTheAudit_AndWhatTheyDidStays()
    {
        var tenant = await app.NewTenantAsync();
        var (subject, other) = ($"user-{Guid.NewGuid():N}", $"user-{Guid.NewGuid():N}");
        using var gone = Reader.Of(app, tenant, Reader.Everything, subject);
        using var stays = Reader.Of(app, tenant, Reader.Everything, other);
        await gone.AssembleAsync();
        await stays.AssembleAsync("Red");

        var (exit, lines) = await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", subject);

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(lines.Single()).StartsWith("1 ");
        var entries = await app.ShowAsync("show-audit", "--tenant", $"{tenant}", "--action", "widgets.assemble_widget");
        var (last, first) = (entries[0].GetRawText(), entries[1].GetRawText());
        await Assert.That(first).Contains(subject).And.DoesNotContain("\"name\":\"USER");
        await Assert.That(first).DoesNotContain("203.0.113.7").And.DoesNotContain("Chrome");
        await Assert.That(last).Contains(other.ToUpperInvariant()).And.Contains("203.0.113.7");
    }

    /// <summary>Whoever asks for it knows when it is done, and who did it is written down.</summary>
    [Test]
    public async Task Erasure_IsTold_AndIsInTheAudit()
    {
        var subject = $"user-{Guid.NewGuid():N}";

        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", subject);

        var told = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM audit.outbox_messages WHERE tenant_id IS NULL AND subject LIKE '%actor.erased%' AND payload::text LIKE '%{subject}%'"
        );
        await Assert.That(told).IsEqualTo(1);
        var entry = (await app.ShowAsync("show-platform-audit", "--action", "audit.erase_actor")).First(one =>
            one.GetRawText().Contains(subject, StringComparison.Ordinal)
        );
        await Assert.That(entry.GetProperty("actor").GetProperty("name").GetString()).IsEqualTo("Eva");
        await Assert.That(entry.GetProperty("reason").GetString()).IsEqualTo("Ana called on Monday");
    }

    /// <summary>Nobody known tried to enter the account of the person: where that was from is theirs, most of the time.</summary>
    [Test]
    public async Task TriesOnTheAccountOfThePerson_LoseWhereTheyWereFrom()
    {
        var id = Guid.CreateVersion7();
        var account = $"{Guid.NewGuid()}";
        await app.ExecuteAsOwnerAsync(
            $"""
            WITH entry AS (
              INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, action, operation_id, actor_type)
              VALUES ('access', now(), '{id}', 'session', 'failure', 'identity.sign_in_with_password', '{id}', 'anonymous') RETURNING occurred_at
            ), origin AS (
              INSERT INTO platform.audit_origins (part, occurred_at, entry_id, value, salt) SELECT 'address', occurred_at, '{id}', 'k1:AAAA', '\x00' FROM entry
            )
            INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, type, id) SELECT 'access', occurred_at, '{id}', 0, 'identity.subject', '{account}' FROM entry
            """
        );

        // Written by mistake: it is nobody's, and takes nothing of the person.
        await app.RunAsync("erase-from-audit", "--actor-type", "terminal", "--actor-id", account);
        var kept = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_origins WHERE entry_id = '{id}'"
        );
        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", account);

        await Assert.That(kept).IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_origins WHERE entry_id = '{id}'"
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>($"SELECT count(*) FROM platform.audit_entries WHERE id = '{id}'")
            )
            .IsEqualTo(1);
    }

    /// <summary>The audit is emptied by a role of its own, so what is asked for is written down before.</summary>
    [Test]
    public async Task Erasure_ThatStopsHalfWay_IsWrittenDownAllTheSame()
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        using var gone = Reader.Of(app, tenant, Reader.Everything, subject);
        await gone.AssembleAsync();
        await app.ExecuteAsOwnerAsync(
            $"ALTER TABLE audit.erasures ADD CONSTRAINT stops_one CHECK (actor_key <> '{subject}' OR erased_at IS NULL)"
        );

        var (exit, lines) = await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", subject);

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(lines).IsEmpty();
        var asked = (await app.ShowAsync("show-platform-audit", "--action", "audit.erase_actor")).Where(one =>
            one.GetRawText().Contains(subject, StringComparison.Ordinal)
        );
        await Assert.That(asked.Single().GetProperty("reason").GetString()).IsEqualTo("Ana called on Monday");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_entries WHERE actor_id = '{subject}' AND actor_name IS NOT NULL"
                )
            )
            .IsEqualTo(0);
    }

    /// <summary>What two things of different kinds may share says nothing of either.</summary>
    [Test]
    public async Task IdThatIsNotUnique_ErasesNothingOfAnybodyElse()
    {
        var id = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"""
            WITH entry AS (
              INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, action, operation_id, actor_type)
              VALUES ('access', now(), '{id}', 'denied', 'denied', 'widgets.archive_widget', '{id}', 'anonymous') RETURNING occurred_at
            ), origin AS (
              INSERT INTO platform.audit_origins (part, occurred_at, entry_id, value, salt) SELECT 'address', occurred_at, '{id}', 'k1:AAAA', '\x00' FROM entry
            )
            INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, type, id) SELECT 'access', occurred_at, '{id}', 0, 'widgets.widget', '5' FROM entry
            """
        );

        await app.RunAsync("erase-from-audit", "--actor-type", "terminal", "--actor-id", "5");

        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_origins WHERE entry_id = '{id}'"
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    [Arguments("erase-from-audit", "--actor-type", "person", "--actor-id", "ana", "--dry-run", "yes")]
    [Arguments("erase-from-audit", "--actor-type", "person")]
    [Arguments("erase-from-audit", "--actor-id", "ana")]
    [Arguments("erase-from-audit", "--actor-type", "person", "--actor-id", "")]
    public async Task CommandThatIsNotWhole_ErasesNobody(params string[] args) =>
        await Assert.That((await app.RunAsync(args)).Exit).IsEqualTo(1);
}
