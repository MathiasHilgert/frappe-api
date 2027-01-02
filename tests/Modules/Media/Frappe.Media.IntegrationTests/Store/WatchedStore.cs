using System.Collections.Concurrent;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Media.Infrastructure.Store;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Media.IntegrationTests.Store;

/// <summary>The real store, which lets a test do something at the one moment nobody else can reach.</summary>
[ExternalEffect]
internal sealed class WatchedStore(S3PictureStore store, ICurrentPrincipal principal, WatchedStore.Moments moments)
    : IPictureStore
{
    public ValueTask<PictureUpload> SignUploadAsync(
        PictureId picture,
        PictureFormat format,
        CancellationToken cancellationToken
    ) => store.SignUploadAsync(picture, format, cancellationToken);

    public async Task<bool> ShowAsync(PictureId picture, CancellationToken cancellationToken)
    {
        await moments.PassShowingAsync(picture);
        var isShown = await store.ShowAsync(picture, cancellationToken);
        await moments.PassAsync(picture);
        return isShown;
    }

    public async Task HideAllAsync(CancellationToken cancellationToken)
    {
        await moments.PassHidingAsync(principal.TenantId!.Value);
        await store.HideAllAsync(cancellationToken);
    }

    public Task DeleteAsync(PictureId picture, CancellationToken cancellationToken) =>
        store.DeleteAsync(picture, cancellationToken);

    public Task<bool> DeleteAllOfAsync(TenantId tenant, CancellationToken cancellationToken) =>
        store.DeleteAllOfAsync(tenant, cancellationToken);

    /// <summary>What the tests of one host asked for.</summary>
    internal sealed class Moments
    {
        /// <summary>A test that fails halfway tells nobody to go on, and a host waits for its messages before it stops.</summary>
        private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1);

        private readonly ConcurrentDictionary<Guid, Func<Task>> _beforeShowing = new();

        private readonly ConcurrentDictionary<Guid, Func<Task>> _afterShowing = new();

        private readonly ConcurrentDictionary<TenantId, Func<Task>> _beforeHiding = new();

        /// <summary>Does something once, before a picture is put where everybody sees it.</summary>
        public void BeforeShowing(Guid picture, Func<Task> work) => _beforeShowing[picture] = work;

        /// <summary>Does something once a picture was put where everybody sees it, once, before anybody is told.</summary>
        public void AfterShowing(Guid picture, Func<Task> work) => _afterShowing[picture] = work;

        /// <summary>Does something once, before the pictures of a business are taken down.</summary>
        public void BeforeHiding(TenantId tenant, Func<Task> work) => _beforeHiding[tenant] = work;

        internal Task PassShowingAsync(PictureId picture) =>
            _beforeShowing.TryRemove(picture.Value, out var work) ? work().WaitAsync(Longest) : Task.CompletedTask;

        internal Task PassHidingAsync(TenantId tenant) =>
            _beforeHiding.TryRemove(tenant, out var work) ? work().WaitAsync(Longest) : Task.CompletedTask;

        internal Task PassAsync(PictureId picture) =>
            _afterShowing.TryRemove(picture.Value, out var work) ? work().WaitAsync(Longest) : Task.CompletedTask;
    }
}
