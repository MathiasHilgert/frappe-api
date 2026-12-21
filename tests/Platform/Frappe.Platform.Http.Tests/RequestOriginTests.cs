using System.Net;
using Microsoft.AspNetCore.Http;

namespace Frappe.Platform.Http.Tests;

public sealed class RequestOriginTests
{
    [Test]
    [Arguments("203.0.113.7", "203.0.113.7")]
    [Arguments("::ffff:203.0.113.7", "203.0.113.7")]
    [Arguments("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    [Arguments("2001:db8:1:2:ffff::1", "2001:db8:1:2::/64")]
    [Arguments("2001:db8:1:3::1", "2001:db8:1:3::/64")]
    [Arguments(null, "")]
    public async Task Origin_IsTheAddress_AndTheNetworkOfASubscriberInIPv6(string? address, string origin)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);

        await Assert.That(RequestOrigin.Of(http)).IsEqualTo(origin);
    }
}
