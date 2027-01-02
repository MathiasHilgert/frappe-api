namespace Frappe.Geo.IntegrationTests;

/// <summary>A place that is there no more, in a country of its own, since other tests count the ones of Argentina.</summary>
[ClassDataSource<ZedlandApp>(Shared = SharedType.PerClass)]
public sealed class RetiredSiteTests(ZedlandApp app)
{
    /// <summary>It is told and not left out: a module may keep its code. Nobody works in a town of a retired country either.</summary>
    [Test]
    public async Task Site_IsRetired_WithItsLocalityOrWithItsCountry()
    {
        await app.ExecuteAsOwnerAsync("UPDATE geo.localities SET is_retired = true WHERE id = 'ZZ-T2'");
        var before = (await IsRetiredAsync("ZZ-T2"), await IsRetiredAsync("ZZ-H"));

        await app.ExecuteAsOwnerAsync("UPDATE geo.countries SET is_retired = true WHERE id = 'ZZ'");
        var after = (await IsRetiredAsync("ZZ-T2"), await IsRetiredAsync("ZZ-H"));

        await Assert.That(before).IsEqualTo((true, false));
        await Assert.That(after).IsEqualTo((true, true));
    }

    private async Task<bool> IsRetiredAsync(string code) =>
        (await FacadeTests.AskAsync(app, (geo, token) => geo.GetSiteAsync(code, token))).Value.IsRetired;
}
