using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Frappe.Platform.Caching;
using Frappe.Platform.Notifications;
using Frappe.Platform.Persistence;
using Testcontainers.Redis;

namespace Frappe.Platform.Testing;

/// <summary>What the platform's capabilities stand on, started once per session: Valkey, an
/// S3-compatible store and an inbox that swallows every email.</summary>
internal sealed class BackingServices : IAsyncDisposable
{
    private const string Bucket = "frappe";
    private const string PublicBucket = "frappe-public";
    private const string AccessKey = "frappe";
    private const string SecretKey = "frappe-secret";
    private const ushort BlobPort = 8333;
    private const ushort MailPort = 8025;

    private readonly RedisContainer _valkey = new RedisBuilder("valkey/valkey:9.2.2").Build();

    private readonly IContainer _blobs = new ContainerBuilder("chrislusf/seaweedfs:4.58")
        .WithEnvironment("AWS_ACCESS_KEY_ID", AccessKey)
        .WithEnvironment("AWS_SECRET_ACCESS_KEY", SecretKey)
        .WithEnvironment("S3_BUCKET", $"{Bucket},{PublicBucket}")
        .WithCommand("mini", "-dir=/data")
        .WithPortBinding(BlobPort, assignRandomHostPort: true)
        .WithWaitStrategy(
            Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(http => http.ForPort(BlobPort).ForPath("/healthz"))
        )
        .Build();

    private readonly IContainer _mail = new ContainerBuilder("axllent/mailpit:v1.35.1")
        .WithPortBinding(MailPort, assignRandomHostPort: true)
        .WithWaitStrategy(
            Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(http => http.ForPort(MailPort).ForPath("/readyz"))
        )
        .Build();

    private Mailbox? _mailbox;

    public Mailbox Mailbox => _mailbox ??= new Mailbox(Address(_mail, MailPort));

    public Task StartAsync() => Task.WhenAll(_valkey.StartAsync(), StartStoreAsync(), _mail.StartAsync());

    public void AddTo(IDictionary<string, string?> settings)
    {
        settings[$"{CacheOptions.Section}:ConnectionString"] = _valkey.GetConnectionString();
        AddSealsTo(settings);
        AddPicturesTo(settings);
        settings[$"{EmailOptions.Section}:Provider"] = nameof(EmailProvider.Mailpit);
        settings[$"{EmailOptions.Section}:Endpoint"] = Address(_mail, MailPort).AbsoluteUri;
        settings[$"{EmailOptions.Section}:From"] = "no-reply@frappe.test";
    }

    public async ValueTask DisposeAsync()
    {
        await _valkey.DisposeAsync();
        await _blobs.DisposeAsync();
        await _mail.DisposeAsync();
        _mailbox?.Dispose();
    }

    private static Uri Address(IContainer container, ushort port) =>
        new UriBuilder(Uri.UriSchemeHttp, container.Hostname, container.GetMappedPublicPort(port)).Uri;

    /// <summary>The copies of the seals of the audit.</summary>
    private void AddSealsTo(IDictionary<string, string?> settings)
    {
        settings[$"{AuditSealOptions.Section}:Endpoint"] = Address(_blobs, BlobPort).AbsoluteUri;
        settings[$"{AuditSealOptions.Section}:Bucket"] = Bucket;
        settings[$"{AuditSealOptions.Section}:AccessKey"] = AccessKey;
        settings[$"{AuditSealOptions.Section}:SecretKey"] = SecretKey;
    }

    /// <summary>The module of the pictures uses the same store here, and a stand-in prepares them.</summary>
    private void AddPicturesTo(IDictionary<string, string?> settings)
    {
        var store = Address(_blobs, BlobPort).AbsoluteUri;
        settings["Media:Store:Endpoint"] = store;
        settings["Media:Store:AccessKey"] = AccessKey;
        settings["Media:Store:SecretKey"] = SecretKey;
        settings["Media:Store:PrivateBucket"] = Bucket;
        settings["Media:Store:PublicBucket"] = PublicBucket;
        settings["Media:Store:PublicAddress"] = $"{store}{PublicBucket}/";
        settings["Media:Worker:BaseAddress"] = PictureWorker.Address;
        settings["Media:Worker:Secret"] = PictureWorker.Secret;
    }

    /// <summary>Anybody reads what is in the public bucket, one by one, as deploy/compose.yaml has it.</summary>
    private async Task StartStoreAsync()
    {
        await _blobs.StartAsync();
        var opened = await _blobs.ExecAsync([
            "sh",
            "-c",
            $"echo 's3.anonymous.set -bucket {PublicBucket} -access Read' | weed shell",
        ]);
        if (opened.ExitCode != 0)
            throw new InvalidOperationException($"The public bucket is not public: {opened.Stderr}");
    }
}
