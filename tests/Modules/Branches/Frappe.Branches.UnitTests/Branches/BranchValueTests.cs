using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>What may be written of a branch, and how it is kept.</summary>
public sealed class BranchValueTests
{
    [Test]
    public async Task Name_IsKeptWithoutTheSpacesAroundIt_AndComparedWithoutCaseNorAccents()
    {
        var name = BranchName.Create("  Villa Ángela ").Value;

        await Assert.That((name.Value, name.Folded)).IsEqualTo(("Villa Ángela", "villa angela"));
    }

    /// <summary>Nobody sees how many spaces there are between two words.</summary>
    [Test]
    public async Task Names_ThatLookTheSame_AreTheSame() =>
        await Assert
            .That(BranchName.Create("Villa   Ángela").Value.Folded)
            .IsEqualTo(BranchName.Create("Villa Ángela").Value.Folded);

    [Test]
    [Arguments(null, BranchName.BlankCode)]
    [Arguments("  ", BranchName.BlankCode)]
    [Arguments("Pal\u202Eermo", BranchName.UnreadableCode)]
    [Arguments("\u200D", BranchName.UnreadableCode)]
    public async Task NameThatNobodyCouldRead_IsRefused(string? written, string code) =>
        await Assert.That(BranchName.Create(written).Error.Code).IsEqualTo(code);

    [Test]
    [Arguments("a", 80, true)]
    [Arguments("🍕", 80, true)]
    [Arguments("a", 81, false)]
    public async Task Name_HasUpTo80Characters(string character, int length, bool isTaken) =>
        await Assert
            .That(BranchName.Create(string.Concat(Enumerable.Repeat(character, length))).IsSuccess)
            .IsEqualTo(isTaken);

    [Test]
    [Arguments("food_truck", true)]
    [Arguments("a", true)]
    [Arguments("", false)]
    [Arguments(null, false)]
    [Arguments("_truck", false)]
    [Arguments("Food", false)]
    [Arguments("food-truck", false)]
    [Arguments("food_truck\n", false)]
    [Arguments("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", true)]
    [Arguments("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    public async Task Code_IsOfOneShape_InEveryList(string? code, bool isOne)
    {
        await Assert.That(BranchTypeCode.Create(code).IsSuccess).IsEqualTo(isOne);
        await Assert.That(TagCode.Create(code).IsSuccess).IsEqualTo(isOne);
        await Assert.That(MomentCode.Create(code).IsSuccess).IsEqualTo(isOne);
        await Assert.That(ClosingReasonCode.Create(code).IsSuccess).IsEqualTo(isOne);
    }

    [Test]
    [Arguments("AR-02000010", true)]
    [Arguments("", false)]
    [Arguments(null, false)]
    [Arguments("AR 02000010", false)]
    [Arguments("AR-0200'--", false)]
    [Arguments("AR-02000010AR-02000010AR-02000010AR-0200", true)]
    [Arguments("AR-02000010AR-02000010AR-02000010AR-02000", false)]
    public async Task Locality_IsACodeOfGeo(string? code, bool isOne) =>
        await Assert.That(LocalityCode.Create(code).IsSuccess).IsEqualTo(isOne);

    [Test]
    [Arguments("ARS", true)]
    [Arguments("ars", false)]
    [Arguments("AR", false)]
    [Arguments("ARSS", false)]
    [Arguments(null, false)]
    public async Task Currency_IsAnIsoCode(string? code, bool isOne) =>
        await Assert.That(CurrencyCode.Create(code).IsSuccess).IsEqualTo(isOne);

    [Test]
    public async Task Service_IsWrittenByItsCode()
    {
        await Assert.That(ServiceCode.Create("eatIn").Value).IsEqualTo(Service.EatIn);
        await Assert.That(ServiceCode.Create("pickup").Value).IsEqualTo(Service.Pickup);
        await Assert.That(ServiceCode.Create("delivery").Value).IsEqualTo(Service.Delivery);
        await Assert.That(ServiceCode.Create("EatIn").Error.Code).IsEqualTo(ServiceCode.UnknownCode);
        await Assert.That(ServiceCode.Create(null).IsFailure).IsTrue();
    }
}
