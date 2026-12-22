using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Tests;

/// <summary>Signing needs no store, so nothing listens at these addresses.</summary>
public sealed class SignedAddressTests
{
    private static readonly TenantId Tenant = new(Guid.CreateVersion7());
    private static readonly BlobName Name = BlobName.Of("samples", "report.pdf");

    [Test]
    public async Task Address_IsTheOneClientsUse_NotTheOneTheHostsUse()
    {
        await using var provider = Build(("PublicEndpoint", "https://files.frappe.test/"));

        var upload = await Store(provider).CreateUploadAsync(Name, "application/pdf", 10, CancellationToken.None);
        var download = await Store(provider).CreateDownloadAsync(Name, CancellationToken.None);

        var expected = $"https://files.frappe.test/frappe/tenants/{Tenant}/samples/report.pdf";
        await Assert.That(upload.Url.GetLeftPart(UriPartial.Path)).IsEqualTo(expected);
        await Assert.That(download.Url.GetLeftPart(UriPartial.Path)).IsEqualTo(expected);
    }

    [Test]
    public async Task Address_StopsWorkingWhenItSays()
    {
        await using var provider = Build(("UploadLifetime", "00:02:00"), ("DownloadLifetime", "00:01:00"));
        var now = TimeProvider.System.GetUtcNow();

        var upload = await Store(provider).CreateUploadAsync(Name, "application/pdf", 10, CancellationToken.None);
        var download = await Store(provider).CreateDownloadAsync(Name, CancellationToken.None);

        await Assert.That(upload.ExpiresAt).IsBetween(now.AddSeconds(119), now.AddSeconds(150));
        await Assert.That(download.ExpiresAt).IsBetween(now.AddSeconds(59), now.AddSeconds(90));
    }

    [Test]
    [Arguments("Endpoint", "")]
    [Arguments("Bucket", "")]
    [Arguments("AccessKey", "")]
    [Arguments("SecretKey", "")]
    [Arguments("DownloadLifetime", "1.00:00:00")]
    public async Task IncompleteConfiguration_IsRefused(string setting, string value)
    {
        await using var provider = Build((setting, value));

        var read = () => provider.GetRequiredService<IOptions<BlobOptions>>().Value;

        await Assert.That(read).Throws<OptionsValidationException>();
    }

    private static IBlobStore Store(IServiceProvider provider) => provider.GetRequiredService<IBlobStore>();

    private static ServiceProvider Build(params (string Name, string Value)[] settings)
    {
        Dictionary<string, string?> complete = new(StringComparer.Ordinal)
        {
            ["Endpoint"] = "http://store:8333/",
            ["Bucket"] = "frappe",
            ["AccessKey"] = "key",
            ["SecretKey"] = "secret",
        };
        foreach (var (name, value) in settings)
            complete[name] = value;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                complete.Select(setting => KeyValuePair.Create($"{BlobOptions.Section}:{setting.Key}", setting.Value))
            )
            .Build();
        return new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddScoped<ICurrentPrincipal, Someone>()
            .AddFrappeBlobs(configuration)
            .BuildServiceProvider();
    }

    private sealed class Someone : ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => Actor.Of(Kind, SubjectId);

        public string? SubjectId => "user-1";

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;

        public TenantId? TenantId => Tenant;
    }
}
