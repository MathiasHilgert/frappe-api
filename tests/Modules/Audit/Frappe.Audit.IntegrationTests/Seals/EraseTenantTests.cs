using Frappe.Audit.IntegrationTests.Operators;

namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>A whole tenant leaves the audit, and its seals go on saying that nobody touched the rest.</summary>
[ClassDataSource<SealsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(SealsApp.Key)]
public sealed class EraseTenantTests(SealsApp app)
{
    [Test]
    public async Task Tenant_LeavesWhatItSaid_AndTheSealsStillHold()
    {
        var (gone, stays) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        await app.WriteAsync(gone);
        var kept = await app.WriteAsync(stays);
        await app.ShowAsync("show-audit", "--tenant", $"{gone}");
        await app.SealAsync();

        var (exit, lines) = await app.RunAsync("erase-from-audit", "--actor-type", "tenant", "--actor-id", $"{gone}");

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(lines.Single()).StartsWith("2 ");
        var left = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(concat_ws(' ', entry.actor_type, coalesce(entry.actor_id, '-'), (entry.actor_name IS NULL)::text, (entry.reason IS NULL)::text,
                target.type, (target.name IS NULL AND target.fields IS NULL)::text), ',' ORDER BY entry.id)
            FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON target.entry_id = entry.id
            WHERE entry.tenant_id = '{gone}'
            """
        );
        await Assert
            .That(left)
            .IsEqualTo("person ana true true widgets.widget true,operator - false false audit.inspection true");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_origins WHERE tenant_id = '{gone}'"
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<bool>(
                    $"SELECT fields IS NOT NULL FROM platform.audit_targets WHERE entry_id = '{kept}'"
                )
            )
            .IsTrue();
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    /// <summary>Written with another letter it is the same id, and what proves the erasure would not say so.</summary>
    [Test]
    public async Task TenantWrittenInAnotherWay_IsNobody()
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant);
        await app.SealAsync();

        var (_, lines) = await app.RunAsync(
            "erase-from-audit",
            "--actor-type",
            "tenant",
            "--actor-id",
            $"{tenant}".ToUpperInvariant()
        );

        await Assert.That(lines.Single()).StartsWith("0 ");
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    public async Task WhatWasWrittenAfterTheErasure_IsMissedWhenItGoes()
    {
        var tenant = await app.NewTenantAsync();
        await app.RunAsync("erase-from-audit", "--actor-type", "tenant", "--actor-id", $"{tenant}");
        var later = await app.WriteAsync(
            tenant,
            $"{TimeProvider.System.GetUtcNow().AddMinutes(30):yyyy-MM-dd HH:mm:ss}+00"
        );
        await app.SealAsync();
        var whole = await app.ProblemsAsync();
        await app.KeepAsync(tenant);

        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_targets SET name = NULL, fields = NULL, content_salt = NULL WHERE entry_id = '{later}'"
        );
        var found = await app.ProblemsAsync();

        await app.PutBackAsync(tenant);

        await Assert.That(whole).IsEmpty();
        await Assert.That(found.Single().Problem).IsEqualTo("emptied");
        await Assert.That(found.Single().Detail).Contains($"{later}");
    }

    /// <summary>Entries of before there were proofs: the seal is of their text, so it stays and the seal holds.</summary>
    [Test]
    public async Task EntryWithNoProofOfItsContent_IsSealedByItsText_AndIsLeft()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_targets SET content_proof = NULL, content_salt = NULL WHERE entry_id = '{id}'"
        );
        await app.SealAsync();

        await app.RunAsync("erase-from-audit", "--actor-type", "tenant", "--actor-id", $"{tenant}");

        await Assert
            .That(
                await app.ScalarAsAuditorAsync<bool>(
                    $"SELECT fields IS NOT NULL FROM platform.audit_targets WHERE entry_id = '{id}'"
                )
            )
            .IsTrue();
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }
}
