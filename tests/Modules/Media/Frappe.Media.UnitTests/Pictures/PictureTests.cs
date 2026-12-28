namespace Frappe.Media.UnitTests.Pictures;

public sealed class PictureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly PictureUse Logo = PictureUse.Create("businesses.logo").Value;
    private static readonly PictureUse Cover = PictureUse.Create("menus.cover").Value;

    [Test]
    public async Task PictureNobodyUses_GoesADayLater()
    {
        var picture = Picture.Request(Now);

        await Assert.That(picture.State).IsEqualTo(PictureState.Requested);
        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddDays(1));
        await Assert.That(picture.IsFor(Logo) && picture.IsFor(Cover)).IsTrue();
    }

    [Test]
    public async Task PictureThatIsUsed_IsPrepared_AndStays()
    {
        var picture = Picture.Request(Now);

        var isToPrepare = picture.Use(Logo, new(3), wantsInline: true, Now.AddMinutes(1));

        await Assert.That(isToPrepare).IsTrue();
        await Assert.That(picture.State).IsEqualTo(PictureState.Preparing);
        await Assert.That(picture.WantsInline).IsTrue();
        await Assert.That(picture.AskedAt).IsEqualTo(Now.AddMinutes(1));
        await Assert.That(picture.GoesAt).IsNull();
        await Assert.That(picture.IsPreparingFor(new(3))).IsTrue();
        await Assert.That(picture.IsPreparingFor(new(2))).IsFalse();
        await Assert.That(picture.IsFor(Logo)).IsTrue();
        await Assert.That(picture.IsFor(Cover)).IsFalse();
    }

    [Test]
    [Arguments(3)]
    [Arguments(2)]
    public async Task ChangeThatIsNotNewer_IsIgnored(long revision)
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);

        var isToPrepare = picture.Use(Logo, new(revision), wantsInline: true, Now.AddHours(1));
        picture.Retire(Logo, new(revision), Now);

        await Assert.That(isToPrepare).IsFalse();
        await Assert.That(picture.WantsInline).IsFalse();
        await Assert.That(picture.IsPreparingFor(new(3))).IsTrue();
    }

    [Test]
    public async Task ReadyPicture_SaysSo_AndIsNotPreparingAnyMore()
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: true, Now);

        picture.BeReady("cGljdHVyZQ==");

        await Assert.That(picture.State).IsEqualTo(PictureState.Ready);
        await Assert.That(picture.HasCopies).IsTrue();
        await Assert.That(picture.IsPreparingFor(new(3))).IsFalse();
        await Assert
            .That(picture.DomainEvents.Single())
            .IsEqualTo(new PictureReady(picture.Id, Logo, new(3), "cGljdHVyZQ=="));
    }

    [Test]
    public async Task RefusedPicture_SaysWhy_AndGoesADayLater()
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);

        picture.Refuse(RefusalReason.TooBig, Now.AddMinutes(1));

        await Assert.That(picture.State).IsEqualTo(PictureState.Refused);
        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddMinutes(1).AddDays(1));
        await Assert
            .That(picture.DomainEvents.Single())
            .IsEqualTo(new PictureRefused(picture.Id, Logo, new(3), RefusalReason.TooBig));
    }

    /// <summary>The file is the same one, so nobody opens it again.</summary>
    [Test]
    [Arguments(RefusalReason.NotAPicture)]
    [Arguments(RefusalReason.Unreadable)]
    [Arguments(RefusalReason.TooBig)]
    public async Task FileThatIsToBlame_IsRefusedAgainAtOnce(object reason)
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);
        picture.Refuse((RefusalReason)reason, Now);

        var isToPrepare = picture.Use(Logo, new(4), wantsInline: false, Now);

        await Assert.That(isToPrepare).IsFalse();
        await Assert.That(picture.State).IsEqualTo(PictureState.Refused);
        await Assert
            .That(picture.DomainEvents[^1])
            .IsEqualTo(new PictureRefused(picture.Id, Logo, new(4), (RefusalReason)reason));
    }

    [Test]
    [Arguments(RefusalReason.Missing)]
    [Arguments(RefusalReason.Failed)]
    public async Task FileThatIsNotToBlame_IsTriedAgain(object reason)
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);
        picture.Refuse((RefusalReason)reason, Now);

        var isToPrepare = picture.Use(Logo, new(4), wantsInline: false, Now);

        await Assert.That(isToPrepare).IsTrue();
        await Assert.That(picture.RefusedBecause).IsNull();
        await Assert.That(picture.IsPreparingFor(new(4))).IsTrue();
    }

    [Test]
    public async Task PictureThatWasSeen_IsSeenThirtyDaysMore()
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);
        picture.BeReady(inline: null);

        picture.Retire(Logo, new(4), Now);

        await Assert.That(picture.State).IsEqualTo(PictureState.Retired);
        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddDays(30));
    }

    /// <summary>Somebody kept its address while it was seen, and does not know that it was asked for again.</summary>
    [Test]
    public async Task PictureThatWasSeen_KeepsItsThirtyDays_WhenItIsAskedForAgainAndCannotBe()
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);
        picture.BeReady(inline: null);
        picture.Retire(Logo, new(4), Now);
        picture.Use(Logo, new(5), wantsInline: false, Now);

        picture.Refuse(RefusalReason.Failed, Now);

        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddDays(30));
    }

    [Test]
    public async Task PictureThatWasNeverSeen_GoesADayAfterItIsTakenAway()
    {
        var picture = Picture.Request(Now);

        picture.Retire(Logo, new(4), Now.AddHours(1));

        await Assert.That(picture.State).IsEqualTo(PictureState.Retired);
        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddHours(25));
        await Assert.That(picture.IsFor(Cover)).IsFalse();
    }

    [Test]
    public async Task RefusedPictureThatIsTakenAway_GoesWhenItHadTo()
    {
        var picture = Picture.Request(Now);
        picture.Use(Logo, new(3), wantsInline: false, Now);
        picture.Refuse(RefusalReason.TooBig, Now);

        picture.Retire(Logo, new(4), Now.AddHours(5));

        await Assert.That(picture.State).IsEqualTo(PictureState.Refused);
        await Assert.That(picture.GoesAt).IsEqualTo(Now.AddDays(1));
    }

    [Test]
    public async Task PictureThatIsGoing_IsForNobody()
    {
        var picture = Picture.Request(Now);

        picture.Go();

        await Assert.That(picture.IsFor(Logo)).IsFalse();
    }
}
