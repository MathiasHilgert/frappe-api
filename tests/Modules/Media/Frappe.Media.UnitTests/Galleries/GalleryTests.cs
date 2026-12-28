namespace Frappe.Media.UnitTests.Galleries;

public sealed class GalleryTests
{
    private readonly Gallery _gallery = new(new(Guid.CreateVersion7()));

    [Test]
    [Arguments(BusinessChange.Closed, BusinessChange.Reopened)]
    [Arguments(BusinessChange.Suspended, BusinessChange.Reinstated)]
    public async Task Business_HidesItsPictures_AndShowsThemAgain(object hides, object shows)
    {
        var isHidden = _gallery.Follow((BusinessChange)hides, new(2)) && !_gallery.IsOpen;
        var isShown = _gallery.Follow((BusinessChange)shows, new(3)) && _gallery.IsOpen;

        await Assert.That(isHidden).IsTrue();
        await Assert.That(isShown).IsTrue();
    }

    [Test]
    public async Task ClosedAndSuspended_IsOpenWhenBothAreOver()
    {
        _gallery.Follow(BusinessChange.Closed, new(2));
        var isNews = _gallery.Follow(BusinessChange.Suspended, new(3));
        var opened = _gallery.Follow(BusinessChange.Reopened, new(4));
        var isOpen = _gallery.IsOpen;
        var lifted = _gallery.Follow(BusinessChange.Reinstated, new(5));

        await Assert.That(isNews || opened || isOpen).IsFalse();
        await Assert.That(lifted && _gallery.IsOpen).IsTrue();
    }

    [Test]
    [Arguments(BusinessChange.Reopened, BusinessChange.Closed)]
    [Arguments(BusinessChange.Reinstated, BusinessChange.Suspended)]
    public async Task ChangeThatIsNotNewer_IsIgnored(object last, object late)
    {
        _gallery.Follow((BusinessChange)last, new(3));

        var older = _gallery.Follow((BusinessChange)late, new(2));
        var same = _gallery.Follow((BusinessChange)late, new(3));

        await Assert.That(older || same).IsFalse();
        await Assert.That(_gallery.IsOpen).IsTrue();
    }

    /// <summary>Each one has its own: a suspension that arrives late is news, whatever was heard of the closure.</summary>
    [Test]
    public async Task OlderSuspension_IsNewsAfterANewerClosure()
    {
        _gallery.Follow(BusinessChange.Reopened, new(9));

        await Assert.That(_gallery.Follow(BusinessChange.Suspended, new(3))).IsTrue();
        await Assert.That(_gallery.IsSuspended).IsTrue();
    }

    [Test]
    public async Task PictureThatIsNotHere_IsToldAsMissing()
    {
        var picture = PictureId.New();
        var use = PictureUse.Create("businesses.logo").Value;

        _gallery.Miss(picture, use, new(7));

        await Assert
            .That(_gallery.DomainEvents.Single())
            .IsEqualTo(new PictureRefused(picture, use, new(7), RefusalReason.Missing));
    }
}
