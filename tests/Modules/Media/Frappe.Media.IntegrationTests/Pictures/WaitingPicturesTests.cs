using System.Collections.Concurrent;

namespace Frappe.Media.IntegrationTests.Pictures;

/// <summary>What waits for its turn, or to be tried again, loses nothing and holds up nobody else's.</summary>
[ClassDataSource<PatientApp>(Shared = SharedType.PerClass), NotInParallel(nameof(WaitingPicturesTests))]
public sealed class WaitingPicturesTests(PatientApp app)
{
    /// <summary>
    /// A host that takes a message and does not begin it loses it after a while, and each time is one of the few it has.
    /// </summary>
    [Test, NotInParallel(nameof(WaitingPicturesTests), Order = 1)]
    public async Task PictureThatIsNotBegun_StaysInTheStream()
    {
        var tenant = await app.NewTenantAsync();
        ConcurrentQueue<long> taken = [];
        List<Guid> pictures = [];
        for (var index = 0; index < 2 * PatientApp.AtOnce; index++)
        {
            var picture = await app.UploadPictureAsync(tenant, $"dish {index}");
            pictures.Add(picture);
            app.Worker.Meanwhile(picture, LookAsync);
        }

        await Task.WhenAll(pictures.Select(picture => app.UseAsync(tenant, picture, revision: 1)));
        foreach (var picture in pictures)
            await app.ToldAsync(tenant, picture, revision: 1, "ready");

        await Assert.That(taken.Max()).IsEqualTo(PatientApp.AtOnce);

        // Until the rest had time to be taken too.
        async Task LookAsync()
        {
            try
            {
                await FrappeApp.WaitUntilAsync(
                    async () =>
                    {
                        var now = await app.Broker.TakenAsync("media", "media-PreparePictureSubscriber");
                        taken.Enqueue(now);
                        return now > PatientApp.AtOnce;
                    },
                    "one more is taken",
                    TimeSpan.FromMilliseconds(500)
                );
            }
            catch (TimeoutException)
            {
                // None was.
            }
        }
    }

    [Test, NotInParallel(nameof(WaitingPicturesTests), Order = 2)]
    public async Task PicturesThatWaitToBeTriedAgain_HoldUpNoOther()
    {
        var tenant = await app.NewTenantAsync();
        List<Guid> waiting = [];
        for (var index = 0; index < PatientApp.AtOnce; index++)
        {
            var picture = await app.UploadPictureAsync(tenant, $"dish {index}");
            app.Worker.Down(picture);
            waiting.Add(picture);
            await app.UseAsync(tenant, picture, revision: 1);
        }

        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(waiting.TrueForAll(picture => app.Worker.AskedOf(picture) > 0)),
            "each one was tried"
        );
        var (_, told) = await app.ReadyAsync(tenant);

        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsTrue();
    }
}
