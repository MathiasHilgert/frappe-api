using Frappe.Branches.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>What another module reads of the branches of a business, in the middle of its own work.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(BranchesApp app)
{
    /// <summary>How a new reader starts: the ones that work, with the versions that the events carry.</summary>
    [Test]
    public async Task List_BringsTheOnesInService_ByPages_WithEveryVersion()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        foreach (var name in new[] { "Uno", "Dos", "Tres" })
            await client.WorkingAsync(name);
        await client.NewAsync("En preparación");
        var closed = await client.WorkingAsync("Cerrada");
        await app.CloseForGoodAsync(closed.Id());

        var first = await app.AskAsync(business, (branches, token) => branches.ListAsync(after: null, 2, token));
        var second = await app.AskAsync(business, (branches, token) => branches.ListAsync(first.Value.Next, 2, token));

        await Assert
            .That((first.Value.Branches.Count, second.Value.Branches.Count, second.Value.Next))
            .IsEqualTo((2, 1, null));
        var all = first.Value.Branches.Concat(second.Value.Branches).ToList();
        await Assert.That(all.Select(one => one.Branch.Name)).IsEquivalentTo(["Uno", "Dos", "Tres"]);
        foreach (var one in all)
        {
            var read = await client.JsonAsync($"branches/{one.BranchId}");
            await Assert.That(one.BranchVersion).IsEqualTo(read.GetProperty("version").GetInt64());
            await Assert
                .That((one.ProfileVersion, one.Profile.Language))
                .IsEqualTo((read.GetProperty("profile").GetProperty("version").GetInt64(), "es-AR"));
            await Assert
                .That(one.ScheduleVersion)
                .IsEqualTo(read.GetProperty("schedule").GetProperty("version").GetInt64());
            await Assert.That(one.Schedule.Hours!.Week.Count).IsEqualTo(7);
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(IBranchesFacade.MaxPage + 1)]
    public async Task Page_HasASize(int limit)
    {
        var business = await app.NewTenantAsync();

        var refused = await app.AskAsync(business, (branches, token) => branches.ListAsync(after: null, limit, token));

        await Assert.That(refused.Error.Kind).IsEqualTo(ErrorKind.Validation);
    }

    /// <summary>Everything is counted: the business, the life of the branch, what it offers and its hours.</summary>
    [Test]
    public async Task Opening_CountsEverything()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        var day = branch.Today().AddDays(2);
        DateTimeOffset At(int hour, int minute) => new(day.ToDateTime(new(hour, minute)), TimeSpan.FromHours(-3));

        var open = await OpeningAsync("pickup", At(10, 0));
        var late = await OpeningAsync("pickup", At(12, 45));
        var closed = await OpeningAsync("pickup", At(15, 0));
        var delivery = await OpeningAsync("delivery", At(10, 0));
        var wrong = await OpeningAsync("by_post", At(10, 0));
        var nobody = await app.AskAsync(business, (branches, token) =>
            branches.GetOpeningAsync(Guid.CreateVersion7(), "pickup", At(10, 0), token)
        );
        app.Businesses.Say(business, KnownBusinesses.Usual with { IsActive = false });
        var suspended = await OpeningAsync("pickup", At(10, 0));

        await Assert
            .That((open.Value.IsOpen, open.Value.AcceptsOrders, open.Value.DecidedBy))
            .IsEqualTo((true, true, "week"));
        await Assert.That(open.Value.OpenUntil).IsEqualTo(At(13, 0));
        await Assert.That((late.Value.IsOpen, late.Value.AcceptsOrders)).IsEqualTo((true, false));
        await Assert.That((closed.Value.IsOpen, closed.Value.OpensAt)).IsEqualTo((false, At(19, 0)));
        await Assert.That(delivery.Value.DecidedBy).IsEqualTo("not_offered");
        await Assert.That(wrong.Error.Kind).IsEqualTo(ErrorKind.Validation);
        await Assert.That(nobody.Error.Kind).IsEqualTo(ErrorKind.NotFound);
        await Assert.That((suspended.Value.IsOpen, suspended.Value.DecidedBy)).IsEqualTo((false, "business"));

        Task<Result<OpeningFacts>> OpeningAsync(string service, DateTimeOffset at) =>
            app.AskAsync(business, (branches, token) => branches.GetOpeningAsync(branch.Id(), service, at, token));
    }

    /// <summary>
    /// As far as the API tells it, and no further: what is asked there is refused, and never a failure of who asks.
    /// </summary>
    [Test]
    [Arguments("in 25 months")]
    [Arguments("25 months ago")]
    [Arguments("in 500 years")]
    [Arguments("the first instant")]
    [Arguments("the last instant")]
    public async Task OpeningTooFarFromNow_IsRefused(string when)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        var now = TimeProvider.System.GetUtcNow();
        var at = when switch
        {
            "in 25 months" => now.AddMonths(25),
            "25 months ago" => now.AddMonths(-25),
            "in 500 years" => now.AddYears(500),
            "the first instant" => DateTimeOffset.MinValue,
            _ => DateTimeOffset.MaxValue,
        };

        var refused = await app.AskAsync(business, (branches, token) =>
            branches.GetOpeningAsync(branch.Id(), "pickup", at, token)
        );

        await Assert.That(refused.IsFailure).IsTrue();
        await Assert.That(refused.Error.Kind).IsEqualTo(ErrorKind.Validation);
    }

    [Test]
    [Arguments(23)]
    [Arguments(-23)]
    public async Task OpeningWithinReach_IsTold(int months)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        var at = TimeProvider.System.GetUtcNow().AddMonths(months);

        var told = await app.AskAsync(business, (branches, token) =>
            branches.GetOpeningAsync(branch.Id(), "pickup", at, token)
        );

        await Assert.That(told.IsSuccess).IsTrue();
        await Assert.That(told.Value.DecidedBy).IsEqualTo("week");
    }

    /// <summary>
    /// The job writes it down within the hour. Whoever starts to follow the branches meanwhile would take a closed one
    /// for open.
    /// </summary>
    [Test]
    public async Task BranchWhoseLastDayEnded_IsNotInService_ThoughNobodyWroteItDown()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ended = await client.WorkingAsync("Uno");
        var closing = await client.WorkingAsync("Dos");
        var working = await client.WorkingAsync("Tres");
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.branches SET last_day = current_date - 3, closing_reason = 'sold' WHERE id = '{ended.Id()}';
            UPDATE branches.branches SET last_day = current_date + 3, closing_reason = 'sold' WHERE id = '{closing.Id()}';
            """
        );

        var first = await app.AskAsync(business, (branches, token) => branches.ListAsync(after: null, 1, token));
        var second = await app.AskAsync(business, (branches, token) => branches.ListAsync(first.Value.Next, 1, token));

        await Assert.That(first.Value.Branches.Single().BranchId).IsEqualTo(closing.Id());
        await Assert.That(second.Value.Branches.Single().BranchId).IsEqualTo(working.Id());
        await Assert.That(second.Value.Next).IsNull();
    }

    [Test]
    public async Task BranchesOfAnotherBusiness_AreNotRead()
    {
        using var stranger = app.Owner(await app.NewTenantAsync());
        var foreign = await stranger.WorkingAsync();
        var business = await app.NewTenantAsync();

        var list = await app.AskAsync(business, (branches, token) => branches.ListAsync(after: null, 10, token));
        var opening = await app.AskAsync(business, (branches, token) =>
            branches.GetOpeningAsync(foreign.Id(), "pickup", TimeProvider.System.GetUtcNow(), token)
        );

        await Assert.That(list.Value.Branches).IsEmpty();
        await Assert.That(opening.Error.Kind).IsEqualTo(ErrorKind.NotFound);
    }
}
