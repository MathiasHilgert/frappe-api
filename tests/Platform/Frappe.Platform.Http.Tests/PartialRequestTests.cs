using System.Text.Json;

namespace Frappe.Platform.Http.Tests;

public sealed class PartialRequestTests
{
    [Test]
    [Arguments("""{"name":"Ana"}""", true, false)]
    [Arguments("""{"name":null}""", true, false)]
    [Arguments("""{"count":3}""", false, true)]
    [Arguments("{}", false, false)]
    public async Task Body_RemembersWhatItSaid_AlsoWhenItSaidNothingOfIt(string body, bool hasName, bool hasCount)
    {
        var request = JsonSerializer.Deserialize<Request>(body, JsonSerializerOptions.Web)!;

        await Assert.That(request.IsSent(nameof(Request.Name))).IsEqualTo(hasName);
        await Assert.That(request.IsSent(nameof(Request.Count))).IsEqualTo(hasCount);
    }

    private sealed class Request : PartialRequest
    {
        public string? Name
        {
            get;
            init => field = Sent(value);
        }

        public int? Count
        {
            get;
            init => field = Sent(value);
        }
    }
}
