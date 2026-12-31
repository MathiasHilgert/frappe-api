using Frappe.Branches.IntegrationTests.Stops;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>
/// One code covers more than one case, and its title is true in every one: these are the cases it would be easy to
/// forget.
/// </summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class RefusalTitleTests(BranchesApp app)
{
    /// <summary>It began yesterday and has no end, so it did not pass.</summary>
    [Test]
    public async Task PeriodThatBeganBefore_IsNotSaidToHavePassed()
    {
        using var client = await OwnerAsync();
        var branch = await client.NewAsync();

        using var refused = await client.PutAsync(
            branch,
            $"periods/{Guid.CreateVersion7()}",
            new { firstDay = $"{branch.Today().AddDays(-1):yyyy-MM-dd}" }
        );

        await Assert.That(await TitleAsync(refused)).IsEqualTo("Algunos de esos días ya pasaron");
    }

    /// <summary>It is written by hand, with no point: there is nothing to be far from.</summary>
    [Test]
    public async Task FirstPointOfAnAddress_IsNotSaidToBeFar()
    {
        using var client = await OwnerAsync();
        var branch = await client.ReadyAsync(await client.NewAsync());

        using var refused = await client.EditAsync(branch, new { point = new { latitude = -34.5, longitude = -58.4 } });

        await Assert
            .That(await TitleAsync(refused))
            .IsEqualTo("Hay que volver a cargar la dirección para poner ahí el punto");
    }

    /// <summary>The day ends at five and this stop at three: it is all of the night before.</summary>
    [Test]
    public async Task StopOfTheSmallHours_IsNotSaidToPassTheEndOfTheDay()
    {
        using var client = await OwnerAsync();
        var truck = await client.NewAsync("Camión", "food_truck");

        using var refused = await client.PostAsync(
            truck,
            "stops",
            StopSteps.Once(truck.Today().AddDays(2), "00:00", "03:00")
        );

        await Assert.That(await TitleAsync(refused)).IsEqualTo("Un turno no entra en el día de trabajo de la sucursal");
    }

    /// <summary>It goes one day alone, and it is still to come: what cannot be done is to cancel a day of it.</summary>
    [Test]
    public async Task SingleStop_IsNotSaidToBeOneThatCannotChange()
    {
        using var client = await OwnerAsync();
        var truck = await client.NewAsync("Camión", "food_truck");
        var day = truck.Today().AddDays(2);
        using var added = await client.PostAsync(truck, "stops", StopSteps.Once(day));
        var stop = (await client.JsonAsync($"branches/{truck.Id()}")).GetProperty("schedule").GetProperty("stops")[0];

        using var refused = await client.PutAsync(
            await client.JsonAsync($"branches/{truck.Id()}"),
            $"stops/{stop.Id()}/cancellations/{day:yyyy-MM-dd}",
            new { }
        );

        await Assert
            .That(await TitleAsync(refused))
            .IsEqualTo("Ese día de la parada no se puede cancelar ni recuperar");
    }

    /// <summary>The field that is wrong says it, or the whole answer when it is of none.</summary>
    private static async Task<string> TitleAsync(HttpResponseMessage refused)
    {
        var problem = await refused.JsonAsync();
        var isOfAField = problem.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0;
        return (isOfAField ? errors[0] : problem).Text("title");
    }

    private async Task<HttpClient> OwnerAsync()
    {
        var client = app.Owner(await app.NewTenantAsync());
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        return client;
    }
}
