using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Places;

public sealed class AddressTests
{
    private static readonly MapPoint Obelisk = MapPoint.Create(-34.6037, -58.3816).Value;

    private static readonly AddressDraft Whole = new(
        "Honduras",
        "5500",
        "C1414",
        "3B",
        "2",
        "Mercado de Palermo",
        Obelisk,
        AddressSource.Search
    );

    [Test]
    public async Task Address_IsReadAsItWasKept_WholeOrWithTheLeastItMaySay()
    {
        var whole = Address.Of(Whole);
        var least = Address.Of(new("Ruta 40", "s/n", null, null, null, null, null, AddressSource.ByHand));

        await Assert.That(Address.FromStorage(whole.Value)).IsEqualTo(whole);
        await Assert.That(Address.FromStorage(least.Value)).IsEqualTo(least);
        await Assert.That(least.Point).IsNull();
        await Assert
            .That((whole.Point, whole.PostalCode, whole.InsideOf))
            .IsEqualTo((Obelisk, "C1414", "Mercado de Palermo"));
    }

    /// <summary>
    /// What is kept is read for years: another shape takes another number, and this one is still read.
    /// </summary>
    [Test]
    public async Task StoredText_NeverChangesItsShape()
    {
        await Assert
            .That(Address.Of(Whole).Value)
            .IsEqualTo("1\nHonduras\n5500\nC1414\n3B\n2\nMercado de Palermo\n-34.6037\n-58.3816\nsearch");
        await Assert.That(() => Address.FromStorage("2\nHonduras")).Throws<FormatException>();
        await Assert.That(() => Address.FromStorage("1\nHonduras")).Throws<FormatException>();
    }

    /// <summary>A corrected one says where it was put too, and one of before is read as it was.</summary>
    [Test]
    public async Task CorrectedAddress_IsKeptWithWhereItWasPut()
    {
        var corrected = Address.Of(Whole).Correcting(North(200)).Value;

        await Assert.That(corrected.Value).StartsWith("2\nHonduras").And.EndsWith("search\n-34.6037\n-58.3816");
        await Assert.That(Address.FromStorage(corrected.Value)).IsEqualTo(corrected);
        await Assert.That((corrected.Point, corrected.PutAt)).IsEqualTo((North(200), Obelisk));
        await Assert.That(corrected.Correcting(Obelisk).Value).IsEqualTo(Address.Of(Whole));
    }

    [Test]
    public async Task WhereSomebodyMayLive_NeverAppearsInALog()
    {
        await Assert.That(Address.Of(Whole).ToString()).IsEqualTo("***");
        await Assert.That(Whole.ToString()).IsEqualTo("***");
        await Assert.That(Obelisk.ToString()).IsEqualTo("***");
    }

    [Test]
    public async Task WordsOnHowToFindTheDoor_ChangeWithoutTheRest()
    {
        var address = Address.Of(Whole).With(Change<string>.To("4A"), default, Change<string>.To(null));

        await Assert
            .That((address.Unit, address.Floor, address.InsideOf, address.Street))
            .IsEqualTo(("4A", "2", null, "Honduras"));
    }

    [Test]
    [Arguments(" Honduras ", 120, "Honduras")]
    [Arguments("", 120, null)]
    [Arguments(null, 120, null)]
    [Arguments("Hon\nduras", 120, null)]
    [Arguments("abcd", 4, "abcd")]
    [Arguments("abcde", 4, null)]
    public async Task Line_IsOneLineThatOthersRead(string? written, int max, string? kept)
    {
        var line = AddressLine.Create(written, max);

        await Assert.That(line.IsSuccess ? line.Value : null).IsEqualTo(kept);
    }

    [Test]
    [Arguments(90, 180, true)]
    [Arguments(-90, -180, true)]
    [Arguments(90.1, 0, false)]
    [Arguments(0, -180.1, false)]
    [Arguments(double.NaN, 0, false)]
    [Arguments(0, double.PositiveInfinity, false)]
    public async Task Point_IsOfTheMap(double latitude, double longitude, bool isOne) =>
        await Assert.That(MapPoint.Create(latitude, longitude).IsSuccess).IsEqualTo(isOne);

    /// <summary>Known distances, by the great circle.</summary>
    [Test]
    [Arguments(-34.6037, -58.3816, 0)]
    [Arguments(-31.4167, -64.1833, 646)]
    [Arguments(40.4168, -3.7038, 10_051)]
    public async Task Distance_IsOverTheGround(double latitude, double longitude, double kilometres) =>
        await Assert
            .That(Obelisk.KilometresTo(MapPoint.Create(latitude, longitude).Value))
            .IsEqualTo(kilometres)
            .Within(10);

    [Test]
    public async Task BranchInPreparation_TakesAnAddress_AndOneInServiceMoves()
    {
        var (preparing, working) = (Palermo(), InService());
        var address = Address.Of(Whole);
        LocalityCode cordoba = new("AR-14014010");

        Must(preparing.SetAddress(address, cordoba, Today, Now));
        Must(working.Relocate(address, cordoba, Today, Now));

        await Assert.That((preparing.Address, preparing.Locality)).IsEqualTo((address, cordoba));
        await Assert.That((working.Address, working.Locality)).IsEqualTo((address, cordoba));
        await Assert
            .That(preparing.Events().Single())
            .IsEqualTo(new AddressSet(preparing.Id, AddressSource.Search, Now));
        await Assert
            .That(working.Events().OfType<BranchMoved>().Single())
            .IsEqualTo(new BranchMoved(working.Id, AddressSource.Search, Now));
        await Assert.That(preparing.Relocate(address, cordoba, Today, Now).Error).IsEqualTo(BranchErrors.NotInService);
        await Assert.That(working.SetAddress(address, cordoba, Today, Now).Error).IsEqualTo(BranchErrors.InService);
    }

    /// <summary>Whoever sends it twice moved once, and nobody is told twice.</summary>
    [Test]
    public async Task SamePlaceAgain_IsNoMove()
    {
        var (preparing, working) = (Palermo(), InService());
        Must(preparing.SetAddress(Address.Of(Whole), preparing.Locality, Today, Now));
        Must(working.Relocate(Address.Of(Whole), working.Locality, Today, Now));

        Must(preparing.SetAddress(Address.Of(Whole), preparing.Locality, Today, Now));
        Must(working.Relocate(Address.Of(Whole), working.Locality, Today, Now));

        await Assert.That(preparing.Events().OfType<AddressSet>()).Count().IsEqualTo(1);
        await Assert.That(working.Events().OfType<BranchMoved>()).Count().IsEqualTo(1);
    }

    /// <summary>
    /// The pin was a little off: it is the same place, whichever way it is said, and nobody is told of a move.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PointThatIsCorrected_IsNoMove(bool isSaidWhole)
    {
        var branch = Moved();

        Must(
            isSaidWhole
                ? branch.Relocate(Address.Of(Whole with { Point = North(250) }), branch.Locality, Today, Now)
                : branch.Edit(new() { Point = North(250) }, Today, Now)
        );

        await Assert.That((branch.Address!.Point, branch.Address.PutAt)).IsEqualTo((North(250), Obelisk));
        await Assert.That(branch.Events().OfType<BranchMoved>()).Count().IsEqualTo(1);
        await Assert.That(branch.Events()[^1]).IsTypeOf<BranchChanged>();
    }

    /// <summary>
    /// Whoever took a session cannot walk a branch across the city by small steps: each one is measured from where it
    /// was put.
    /// </summary>
    [Test]
    public async Task ManySmallCorrections_NeverAddUpToAMove()
    {
        var branch = Moved();
        Must(branch.Edit(new() { Point = North(250) }, Today, Now));

        var further = branch.Edit(new() { Point = North(500), Name = Name("Otra") }, Today, Now);
        Must(branch.Relocate(Address.Of(Whole with { Point = North(250) }), branch.Locality, Today, Now));
        var again = branch.Edit(new() { Point = North(500) }, Today, Now);

        await Assert
            .That((further.Error, again.Error))
            .IsEqualTo((BranchErrors.PointIsAnotherPlace, BranchErrors.PointIsAnotherPlace));
        await Assert.That((branch.Address!.Point, branch.Name)).IsEqualTo((North(250), Name("Palermo")));
        await Assert.That(branch.Events().OfType<BranchMoved>()).Count().IsEqualTo(1);
    }

    /// <summary>Said again whole and with the password, it is put there, and corrected from there on.</summary>
    [Test]
    public async Task PointThatIsFurther_IsAMove()
    {
        var branch = Moved();

        Must(branch.Relocate(Address.Of(Whole with { Point = North(500) }), branch.Locality, Today, Now));
        Must(branch.Edit(new() { Point = North(700) }, Today, Now));

        await Assert.That(branch.Events().OfType<BranchMoved>()).Count().IsEqualTo(2);
        await Assert.That(branch.Address!.PutAt).IsEqualTo(North(500));
    }

    /// <summary>With no point there is nothing to measure from, and taking it away is no correction.</summary>
    [Test]
    public async Task PointThatWasNotThere_IsNotCorrected()
    {
        var branch = InService();
        Must(branch.Relocate(Address.Of(Whole with { Point = null }), branch.Locality, Today, Now));

        var first = branch.Edit(new() { Point = Obelisk }, Today, Now);
        Must(branch.Relocate(Address.Of(Whole), branch.Locality, Today, Now));
        Must(branch.Relocate(Address.Of(Whole with { Point = null }), branch.Locality, Today, Now));

        await Assert.That(first.Error).IsEqualTo(BranchErrors.PointIsAnotherPlace);
        await Assert.That(branch.Events().OfType<BranchMoved>()).Count().IsEqualTo(3);
        await Assert
            .That(Palermo().Edit(new() { Point = Obelisk }, Today, Now).Error)
            .IsEqualTo(BranchErrors.NoAddress);
    }

    /// <summary>A kitchen at home that moves to another home goes on hiding where it is.</summary>
    [Test]
    public async Task HiddenAddress_IsShownByOneActAlone()
    {
        var branch = InService();
        branch.HideAddress(Now);
        Must(branch.Relocate(Address.Of(Whole), branch.Locality, Today, Now));
        Must(branch.Edit(new() { Type = Type("stand") }, Today, Now));
        await Assert.That(branch.IsAddressPublic).IsFalse();

        Must(branch.PublishAddress(Today, Now));
        Must(branch.PublishAddress(Today, Now));

        await Assert.That(branch.IsAddressPublic).IsTrue();
        await Assert.That(branch.Events().OfType<AddressPublished>()).Count().IsEqualTo(1);
        await Assert.That(branch.Events().OfType<AddressHidden>()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Contact_IsItsOwnFieldByField_AndGivenBackWhenItIsEmptied()
    {
        var branch = Palermo();
        var phone = PhoneNumber.Create("+5491155550000").Value;

        Must(branch.Edit(new() { Contact = new() { Phone = Change<PhoneNumber>.To(phone) } }, Today, Now));
        await Assert.That((branch.Phone, branch.Email)).IsEqualTo((phone, null));

        Must(branch.Edit(new() { Contact = ContactChanges.InheritAll }, Today, Now));
        await Assert.That(branch.Phone).IsNull();
    }

    [Test]
    public async Task DoorOfABranchWithNoAddress_IsRefused()
    {
        var changes = new BranchChanges { Unit = Change<string>.To("3B") };

        await Assert.That(Palermo().Edit(changes, Today, Now).Error).IsEqualTo(BranchErrors.NoAddress);
    }

    [Test]
    public async Task EachPieceOfAContact_HasItsOwnCode()
    {
        string[] codes =
        [
            PhoneNumber.Create("1").Error.Code,
            ContactEmail.Create("a").Error.Code,
            Website.Create("a").Error.Code,
            InstagramUser.Create("?").Error.Code,
            FacebookUser.Create("?").Error.Code,
            TikTokUser.Create("?").Error.Code,
            XUser.Create("?").Error.Code,
        ];

        await Assert
            .That(string.Join(' ', codes))
            .IsEqualTo(
                "branches.phone_number.invalid branches.contact_email.invalid branches.website.invalid branches.instagram_user.invalid branches.facebook_user.invalid branches.tiktok_user.invalid branches.x_user.invalid"
            );
        await Assert.That(PhoneNumber.Create("+5491155550000").Value.ToString()).IsEqualTo("***");
        await Assert.That(ContactEmail.Create("a@b.com").Value.ToString()).IsEqualTo("***");
    }

    private static MapPoint North(double metres) =>
        MapPoint.Create(Obelisk.Latitude + (metres / 111_195), Obelisk.Longitude).Value;

    private static Branch Moved()
    {
        var branch = InService();
        Must(branch.Relocate(Address.Of(Whole), branch.Locality, Today, Now));
        return branch;
    }
}
