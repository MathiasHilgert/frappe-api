using Frappe.Platform.Scheduling;

namespace Frappe.Media.IntegrationTests.Erasures;

/// <summary>The platform empties the tables of a business that is erased, and this module its files.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession)]
public sealed class EraseFilesTests(MediaApp app)
{
    [Test]
    public async Task ErasedBusiness_KeepsNoFile_AndNobodyElseLosesOne()
    {
        var (gone, stays) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var (picture, told) = await app.ReadyAsync(gone);
        var (_, ofOther) = await app.ReadyAsync(stays);
        await EraseAsync(gone);
        var missing = await MissingAsync(gone);

        var outcome = await app.Launcher.RunAsync(
            "media.erase_files",
            TimeProvider.System.GetUtcNow(),
            CancellationToken.None
        );

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(missing).Contains("media_files").And.Contains("media");
        await Assert.That(await MissingAsync(gone)).DoesNotContain("media_files");
        await Assert.That(await app.FilesAsync(gone, picture)).IsEmpty();
        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsFalse();
        await Assert.That(await PictureSteps.IsSeenAsync(ofOther)).IsTrue();
    }

    private async Task EraseAsync(TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await using var session = await scope
            .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
            .BeginAsync(scope.ServiceProvider, new(Tenant: null, ReadOnly: false), CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<ITenantErasures>().AskAsync(tenant, CancellationToken.None);
        await Assert.That(await session.CommitAsync(CancellationToken.None)).IsNull();
    }

    private async Task<IReadOnlyList<string>> MissingAsync(TenantId tenant)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var erasures = scope.ServiceProvider.GetRequiredService<ITenantErasures>();
        return (await erasures.FindAsync(tenant, CancellationToken.None))!.Missing;
    }
}
