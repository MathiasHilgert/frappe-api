using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Store;

internal sealed class PublicPictureAddresses(PictureKeys keys, IOptions<StoreOptions> options) : IPictureAddresses
{
    public PictureAddresses Of(PictureId picture) =>
        new(Address(keys.Copy(picture, PictureKeys.Large)), Address(keys.Copy(picture, PictureKeys.Small)));

    // With or without a slash at its end, the address is the folder where the files are.
    private Uri Address(string key) => new($"{options.Value.PublicAddress!.AbsoluteUri.TrimEnd('/')}/{key}");
}
