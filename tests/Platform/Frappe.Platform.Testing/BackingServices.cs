using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Frappe.Platform.Blobs;
using Frappe.Platform.Caching;
using Frappe.Platform.Notifications;
using Testcontainers.Redis;

namespace Frappe.Platform.Testing;

/// <summary>What the platform's capabilities stand on, started once per session: Valkey, an
/// S3-compatible store and an inbox that swallows every email.</summary>
internal sealed class BackingServices : IAsyncDisposable
{
    private const string Bucket = "frappe";
    private const string AccessKey = "frappe";
    private const string SecretKey = "frappe-secret";
    private const ushort BlobPort = 8333;
    private const ushort MailPort = 8025;

    private readonly RedisContainer _valkey = new RedisBuilder("valkey/valkey:9.2.2").Build();

    private readonly IContainer _blobs = new ContainerBuilder("chrislusf/seaweedfs:4.58")
        .WithEnvironment("AWS_ACCESS_KEY_ID", AccessKey)
        .WithEnvironment("AWS_SECRET_ACCESS_KEY", SecretKey)
        .WithEnvironment("S3_BUCKET", Bucket)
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

    public Task StartAsync() => Task.WhenAll(_valkey.StartAsync(), _blobs.StartAsync(), _mail.StartAsync());

    public void AddTo(IDictionary<string, string?> settings)
    {
        settings[$"{CacheOptions.Section}:ConnectionString"] = _valkey.GetConnectionString();
        settings[$"{BlobOptions.Section}:Endpoint"] = Address(_blobs, BlobPort).AbsoluteUri;
        settings[$"{BlobOptions.Section}:Bucket"] = Bucket;
        settings[$"{BlobOptions.Section}:AccessKey"] = AccessKey;
        settings[$"{BlobOptions.Section}:SecretKey"] = SecretKey;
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
}
