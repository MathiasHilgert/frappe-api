using Frappe.Media.Infrastructure.Store;
using Microsoft.Extensions.Options;

namespace Frappe.Media.IntegrationTests.Store;

/// <summary>A host that would show what is private, or say it in the clear, does not start.</summary>
public sealed class StoreOptionsTests
{
    [Test]
    [Arguments("http://seaweedfs:8333/", true)]
    [Arguments("http://localhost:8333/", true)]
    [Arguments("https://store.example.com/", true)]
    [Arguments("http://store.example.com/", false)]
    public async Task Files_NeverTravelInTheClear(string address, bool isTaken)
    {
        Uri told = new(address);
        StoreOptions[] each =
        [
            Whole(store => store.Endpoint = told),
            Whole(store => store.PublicEndpoint = told),
            Whole(store => store.WorkerEndpoint = told),
            Whole(store => store.PublicAddress = told),
        ];

        foreach (var options in each)
            await Assert.That(Validate(options).Succeeded).IsEqualTo(isTaken);
    }

    [Test]
    public async Task OneBucketForBoth_WouldShowWhatIsPrivate()
    {
        var result = Validate(Whole(store => store.PublicBucket = store.PrivateBucket));

        await Assert.That(result.Failed).IsTrue();
        await Assert.That(result.FailureMessage).Contains("bucket");
    }

    private static ValidateOptionsResult Validate(StoreOptions options) =>
        new StoreOptionsValidator().Validate(Options.DefaultName, options);

    private static StoreOptions Whole(Action<StoreOptions> change)
    {
        StoreOptions options = new()
        {
            Endpoint = new("https://store.example.com/"),
            AccessKey = "key",
            SecretKey = "secret",
            PrivateBucket = "private",
            PublicBucket = "public",
            PublicAddress = new("https://pictures.example.com/"),
        };
        change(options);
        return options;
    }
}
