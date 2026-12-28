using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Widgets.Application.Photos;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class FeatureFlagTests(WidgetsApp app)
{
    [Test]
    public async Task Flag_IsOffUntilItsTenantTurnsItOn_AndNoOtherTenantSeesIt()
    {
        var with = await app.NewTenantAsync();
        var without = await app.NewTenantAsync();
        await app.SetFeatureAsync(with, WidgetPhotos.Feature.Name);

        await Assert.That(await IsEnabledAsync(with, WidgetPhotos.Feature)).IsTrue();
        await Assert.That(await IsEnabledAsync(with, new FeatureFlag("widgets.something-else"))).IsFalse();
        await Assert.That(await IsEnabledAsync(without, WidgetPhotos.Feature)).IsFalse();
    }

    [Test]
    public async Task Flag_TurnedOff_IsOff()
    {
        var tenant = await app.NewTenantAsync();
        await app.SetFeatureAsync(tenant, WidgetPhotos.Feature.Name, enabled: false);

        await Assert.That(await IsEnabledAsync(tenant, WidgetPhotos.Feature)).IsFalse();
    }

    [Test]
    public async Task Flags_AreReadThroughTheCache()
    {
        var tenant = await app.NewTenantAsync();
        await app.SetFeatureAsync(tenant, WidgetPhotos.Feature.Name);
        await Assert.That(await IsEnabledAsync(tenant, WidgetPhotos.Feature)).IsTrue();

        await app.SetFeatureAsync(tenant, WidgetPhotos.Feature.Name, enabled: false);

        await Assert.That(await IsEnabledAsync(tenant, WidgetPhotos.Feature)).IsTrue();
    }

    [Test]
    public async Task Flags_OfAnotherTenant_AreHiddenByTheDatabaseItself()
    {
        var owner = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        await app.SetFeatureAsync(owner, WidgetPhotos.Feature.Name);
        var count = $"SELECT count(*) FROM platform.feature_flags WHERE tenant_id = '{owner}'";

        await Assert.That(await app.ScalarAsRuntimeAsync<long>(owner, count)).IsEqualTo(1);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(other, count)).IsEqualTo(0);
    }

    private async Task<bool> IsEnabledAsync(TenantId tenant, FeatureFlag flag)
    {
        bool? enabled = null;
        await app.WidgetsClientFor(tenant)
            .ReadAsync(
                async (services, token) =>
                {
                    enabled = await services.GetRequiredService<IFeatureFlags>().IsEnabledAsync(flag, token);
                    return Result.Success;
                }
            );
        return enabled ?? throw new InvalidOperationException("The flag was never asked for.");
    }
}
