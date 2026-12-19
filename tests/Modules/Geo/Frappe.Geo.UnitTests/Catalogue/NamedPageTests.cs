using Frappe.Geo.Application.Catalogue;
using Frappe.Platform.Application.Abstractions.Paging;
using TUnit.Assertions.Enums;

namespace Frappe.Geo.UnitTests.Catalogue;

public sealed class NamedPageTests
{
    private static readonly (string Code, string Name)[] Rows =
    [
        ("c", "beta"),
        ("b", "Alpha"),
        ("a", "beta"),
        ("d", "Ámbar"),
    ];

    [Test]
    public async Task Page_IsInNameOrder_WhateverTheCapitals_AndTheCodeBreaksTies()
    {
        var page = NamedPage.Of(Rows, row => row.Name, row => row.Code, OffsetRequest.Create(1, 10).Value);

        await Assert
            .That(page.Items.Select(row => row.Code))
            .IsEquivalentTo(["b", "d", "a", "c"], CollectionOrdering.Matching);
        await Assert.That(page.Total).IsEqualTo(4);
    }

    [Test]
    public async Task Page_HoldsItsShare_AndTheTotalCountsEverything()
    {
        var page = NamedPage.Of(Rows, row => row.Name, row => row.Code, OffsetRequest.Create(2, 3).Value);

        await Assert.That(page.Items.Select(row => row.Code)).IsEquivalentTo(["c"]);
        await Assert.That(page.Total).IsEqualTo(4);
        await Assert.That(page.Page).IsEqualTo(2);
    }
}
