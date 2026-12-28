namespace Frappe.Widgets.UnitTests.Widgets;

public sealed class WidgetPhotoTests
{
    private readonly Widget _widget = new WidgetBuilder().Build();

    [Test]
    public async Task PhotoThatIsChosen_IsSeenOnceItIsReady()
    {
        var photo = PhotoId.New();

        var chosen = _widget.ChoosePhoto(photo);
        var seenBefore = _widget.Photo;
        _widget.ShowPhoto(Ready(photo), new(1));

        await Assert.That(chosen.IsSuccess).IsTrue();
        await Assert.That(seenBefore).IsNull();
        await Assert.That(_widget.Photo).IsEqualTo(photo);
        await Assert.That(_widget.PhotoLargeUrl).IsEqualTo(Ready(photo).LargeUrl);
        await Assert.That(_widget.PhotoSmallUrl).IsEqualTo(Ready(photo).SmallUrl);
        await Assert.That(_widget.NextPhoto).IsNull();
    }

    [Test]
    public async Task SamePhotoAgain_ChangesNothing()
    {
        var photo = PhotoId.New();
        Choose(photo);
        Choose(photo);
        _widget.ShowPhoto(Ready(photo), new(1));
        Choose(photo);

        await Assert.That(_widget.PhotoRevision).IsEqualTo(new PhotoRevision(1));
    }

    [Test]
    public async Task AnotherPhoto_TakesThePlaceOfTheOneBefore_WhenItIsReady()
    {
        var (first, second) = (PhotoId.New(), PhotoId.New());
        Choose(first);
        _widget.ShowPhoto(Ready(first), new(1));

        Choose(second);
        var meanwhile = _widget.Photo;
        _widget.ShowPhoto(Ready(second), new(2));

        await Assert.That(meanwhile).IsEqualTo(first);
        await Assert.That(_widget.Photo).IsEqualTo(second);
    }

    [Test]
    public async Task PhotoChosenBeforeTheLastWasReady_IsTheOneWaitedFor()
    {
        var (first, second) = (PhotoId.New(), PhotoId.New());
        Choose(first);

        Choose(second);
        _widget.ShowPhoto(Ready(first), new(1));

        await Assert.That(_widget.Photo).IsNull();
        await Assert.That(_widget.NextPhoto).IsEqualTo(second);
    }

    [Test]
    public async Task PhotoBefore_ChosenAgain_IsStillSeen_AndNoneIsWaitedFor()
    {
        var (first, second) = (PhotoId.New(), PhotoId.New());
        Choose(first);
        _widget.ShowPhoto(Ready(first), new(1));
        Choose(second);

        Choose(first);
        _widget.ShowPhoto(Ready(second), new(2));

        await Assert.That(_widget.Photo).IsEqualTo(first);
        await Assert.That(_widget.NextPhoto).IsNull();
        await Assert.That(_widget.PhotoRevision).IsEqualTo(new PhotoRevision(3));
    }

    [Test]
    public async Task PhotoThatIsRefused_LeavesTheOneBefore()
    {
        var (first, second) = (PhotoId.New(), PhotoId.New());
        Choose(first);
        _widget.ShowPhoto(Ready(first), new(1));
        Choose(second);

        _widget.RefusePhoto(second, new(1));
        var afterAnOldAnswer = _widget.NextPhoto;
        _widget.RefusePhoto(second, new(2));

        await Assert.That(afterAnOldAnswer).IsEqualTo(second);
        await Assert.That(_widget.NextPhoto).IsNull();
        await Assert.That(_widget.Photo).IsEqualTo(first);
    }

    private static WidgetPhoto Ready(PhotoId photo) =>
        new(
            photo,
            new($"https://pictures.example.com/{photo.Value}/large.webp"),
            new($"https://pictures.example.com/{photo.Value}/small.webp")
        );

    private void Choose(PhotoId photo)
    {
        if (_widget.ChoosePhoto(photo).IsFailure)
            throw new InvalidOperationException("An active widget takes any photo.");
    }
}
