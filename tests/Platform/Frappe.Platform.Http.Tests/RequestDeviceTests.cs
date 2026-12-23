namespace Frappe.Platform.Http.Tests;

public sealed class RequestDeviceTests
{
    [Test]
    [Arguments(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36",
        "Chrome, Windows"
    )]
    [Arguments(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0",
        "Edge, Windows"
    )]
    [Arguments(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 19_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/19.1 Mobile/15E148 Safari/604.1",
        "Safari, iPhone"
    )]
    [Arguments("Mozilla/5.0 (X11; Linux x86_64; rv:146.0) Gecko/20100101 Firefox/146.0", "Firefox, Linux")]
    [Arguments(
        "Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/29.0 Chrome/143.0.0.0 Mobile Safari/537.36",
        "Samsung Internet, Android"
    )]
    [Arguments("something on Linux", "Linux")]
    [Arguments("curl/8.17.0", null)]
    [Arguments("", null)]
    [Arguments(null, null)]
    public async Task Device_IsSaidAsItsOwnerWould(string? userAgent, string? device) =>
        await Assert.That(RequestDevice.Of(userAgent)).IsEqualTo(device);
}
