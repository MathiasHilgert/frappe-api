using Frappe.Platform.Application.Abstractions.Paging;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class PagingTests
{
    private static readonly string[] Sortable = ["createdAt", "name"];

    [Test]
    public async Task PageRequest_WithNothing_IsTheFirstPageOfTheDefaultSize()
    {
        var page = PageRequest.Create(limit: null, cursor: null);

        await Assert.That(page.Value.Limit).IsEqualTo(PageLimits.Default);
        await Assert.That(page.Value.After).IsNull();
        await Assert.That(page.Value.Fetch).IsEqualTo(PageLimits.Default + 1);
    }

    [Test]
    [Arguments(1)]
    [Arguments(PageLimits.Max)]
    public async Task PageRequest_WithALimitInRange_Accepts(int limit) =>
        await Assert.That(PageRequest.Create(limit, cursor: null).Value.Limit).IsEqualTo(limit);

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(PageLimits.Max + 1)]
    public async Task PageRequest_WithALimitOutOfRange_NamesTheLimit(int limit)
    {
        var page = PageRequest.Create(limit, cursor: null);

        await Assert.That(page.IsFailure).IsTrue();
        await Assert.That(page.Error.FieldErrors[0].Field).IsEqualTo("limit");
        await Assert.That(page.Error.FieldErrors[0].Code).IsEqualTo(PagingErrors.LimitOutOfRangeCode);
    }

    [Test]
    public async Task Cursor_RoundTripsTheIdItWasMadeFrom_AndIsOpaque()
    {
        var id = Guid.CreateVersion7();

        var cursor = Cursor.Encode(id);
        var page = PageRequest.Create(limit: 10, cursor);

        await Assert.That(cursor).IsNotEqualTo(id.ToString());
        await Assert.That(page.Value.After).IsEqualTo(id);
    }

    [Test]
    [Arguments("")]
    [Arguments("nope")]
    [Arguments("0193a5b0-7c1e-7d2a-8f3b-1a2b3c4d5e6f")]
    [Arguments("!!!!!!!!!!!!!!!!!!!!!!")]
    [Arguments("AAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task PageRequest_WithACursorThisApiNeverReturned_NamesTheCursor(string cursor)
    {
        var page = PageRequest.Create(limit: null, cursor);

        await Assert.That(page.IsFailure).IsTrue();
        await Assert.That(page.Error.FieldErrors[0].Field).IsEqualTo("cursor");
        await Assert.That(page.Error.FieldErrors[0].Code).IsEqualTo(PagingErrors.InvalidCursorCode);
    }

    [Test]
    public async Task PageRequest_WithSeveralInvalidValues_ReturnsEveryError()
    {
        var page = PageRequest.Create(limit: 0, cursor: "nope");

        await Assert.That(page.Error.FieldErrors.Select(error => error.Field)).IsEquivalentTo(["limit", "cursor"]);
    }

    [Test]
    public async Task CursorPage_WithTheExtraItem_DropsIt_AndPointsAfterTheLastKept()
    {
        Guid[] fetched = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];
        var request = PageRequest.Create(limit: 2, cursor: null).Value;

        var page = CursorPage.From(fetched, request, id => id);

        await Assert.That(page.Items).IsEquivalentTo(fetched[..2]);
        await Assert.That(page.NextCursor).IsEqualTo(Cursor.Encode(fetched[1]));
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    public async Task CursorPage_WithoutTheExtraItem_IsTheLastPage(int count)
    {
        Guid[] fetched = [.. Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7())];
        var request = PageRequest.Create(limit: 2, cursor: null).Value;

        var page = CursorPage.From(fetched, request, id => id);

        await Assert.That(page.Items.Count).IsEqualTo(count);
        await Assert.That(page.NextCursor).IsNull();
    }

    [Test]
    public async Task OffsetRequest_WithNothing_IsTheFirstPageOfTheDefaultSize()
    {
        var page = OffsetRequest.Create(page: null, pageSize: null).Value;

        await Assert.That(page.Page).IsEqualTo(1);
        await Assert.That(page.PageSize).IsEqualTo(PageLimits.Default);
        await Assert.That(page.Skip).IsEqualTo(0);
    }

    [Test]
    public async Task OffsetRequest_ForALaterPage_SkipsThePagesBeforeIt()
    {
        var page = OffsetRequest.Create(page: 3, pageSize: 20).Value;

        await Assert.That(page.Skip).IsEqualTo(40);
    }

    [Test]
    [Arguments(0, 10, "page")]
    [Arguments(1, 0, "pageSize")]
    [Arguments(1, PageLimits.Max + 1, "pageSize")]
    public async Task OffsetRequest_OutOfRange_NamesTheParameter(int number, int size, string field)
    {
        var page = OffsetRequest.Create(number, size);

        await Assert.That(page.IsFailure).IsTrue();
        await Assert.That(page.Error.FieldErrors[0].Field).IsEqualTo(field);
    }

    [Test]
    [Arguments(int.MaxValue, 1)]
    [Arguments(21_474_837, PageLimits.Max)]
    public async Task OffsetRequest_ForTheLastPageThatCanBeSkippedTo_Accepts(int number, int size) =>
        await Assert.That(OffsetRequest.Create(number, size).Value.Skip).IsEqualTo((number - 1) * size);

    [Test]
    [Arguments(21_474_838, PageLimits.Max)]
    [Arguments(int.MaxValue, 2)]
    [Arguments(int.MaxValue, PageLimits.Max)]
    public async Task OffsetRequest_ForAPageTooHighToSkipTo_NamesThePage(int number, int size)
    {
        var page = OffsetRequest.Create(number, size);

        await Assert.That(page.IsFailure).IsTrue();
        await Assert.That(page.Error.FieldErrors[0].Field).IsEqualTo("page");
        await Assert.That(page.Error.FieldErrors[0].Code).IsEqualTo(PagingErrors.PageOutOfRangeCode);
    }

    [Test]
    public async Task OffsetPage_SaysWhichPageItIs_AndTheTotalOfTheList()
    {
        var request = OffsetRequest.Create(page: 2, pageSize: 2).Value;

        var page = OffsetPage.From(["C"], request, total: 3);

        await Assert.That(page.Items).IsEquivalentTo(["C"]);
        await Assert.That(page.Page).IsEqualTo(2);
        await Assert.That(page.PageSize).IsEqualTo(2);
        await Assert.That(page.Total).IsEqualTo(3);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("  ")]
    public async Task Sort_WithNothing_IsTheFirstAllowedFieldAscending(string? sort)
    {
        var order = SortField.Parse(sort, Sortable).Value;

        await Assert.That(order.Count).IsEqualTo(1);
        await Assert.That(order[0].Name).IsEqualTo("createdAt");
        await Assert.That(order[0].Descending).IsFalse();
    }

    [Test]
    public async Task Sort_WithSeveralFields_KeepsTheirOrder_AndReadsTheDash()
    {
        var order = SortField.Parse("-name, createdAt", Sortable).Value;

        await Assert.That(order.Select(field => field.Name)).IsEquivalentTo(["name", "createdAt"]);
        await Assert.That(order[0].Descending).IsTrue();
        await Assert.That(order[1].Descending).IsFalse();
    }

    [Test]
    [Arguments("price")]
    [Arguments("Name")]
    [Arguments("name,")]
    [Arguments("-")]
    [Arguments("name;drop")]
    public async Task Sort_WithAFieldThatIsNotAllowed_NamesSort(string sort)
    {
        var order = SortField.Parse(sort, Sortable);

        await Assert.That(order.IsFailure).IsTrue();
        await Assert.That(order.Error.FieldErrors[0].Field).IsEqualTo("sort");
        await Assert.That(order.Error.FieldErrors[0].Code).IsEqualTo(PagingErrors.UnknownSortFieldCode);
    }

    [Test]
    [Arguments("name,-createdAt")]
    [Arguments("name,name")]
    public async Task Sort_OfAListThatSortsByOneField_RefusesASecond(string sort)
    {
        var order = SortField.ParseOne(sort, Sortable);

        await Assert.That(order.IsFailure).IsTrue();
        await Assert.That(order.Error.FieldErrors[0].Field).IsEqualTo("sort");
        await Assert.That(order.Error.FieldErrors[0].Code).IsEqualTo(PagingErrors.SeveralSortFieldsCode);
    }

    [Test]
    public async Task Sort_OfAListThatSortsByOneField_ReadsIt_AndDefaultsToTheFirstAllowed()
    {
        var named = SortField.ParseOne("-name", Sortable).Value;
        var silent = SortField.ParseOne(null, Sortable).Value;

        await Assert.That(named.Name).IsEqualTo("name");
        await Assert.That(named.Descending).IsTrue();
        await Assert.That(silent.Name).IsEqualTo("createdAt");
    }
}
