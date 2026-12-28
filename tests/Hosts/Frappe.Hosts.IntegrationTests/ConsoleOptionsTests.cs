using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>Every module that links to the console reads one address, and a wrong one is found before any mail.</summary>
public sealed class ConsoleOptionsTests
{
    [Test]
    [Arguments("https://console.example.com/", "https://console.example.com/invitations#token=1")]
    [Arguments("https://example.com/console/", "https://example.com/console/invitations#token=1")]
    [Arguments("http://localhost:5173/", "http://localhost:5173/invitations#token=1")]
    public async Task Page_IsBelowTheConsole_ForEveryModule(string address, string page)
    {
        var console = Read(address);

        await Assert.That(console.At("invitations#token=1").OriginalString).IsEqualTo(page);
    }

    /// <summary>What goes after the <c>#</c> opens an account: it never leaves for somebody else's address.</summary>
    [Test]
    [Arguments("//evil.example/invitations#token=1")]
    [Arguments("https://evil.example/invitations#token=1")]
    [Arguments("/invitations#token=1")]
    [Arguments("../invitations#token=1")]
    public async Task PageOutsideTheConsole_IsRefused(string page) =>
        await Assert.That(() => Read("https://example.com/console/").At(page)).Throws<ArgumentException>();

    [Test]
    [Arguments(null)]
    [Arguments("/console/")]
    [Arguments("console.example.com/")]
    [Arguments("https://example.com/console")]
    [Arguments("http://console.example.com/")]
    [Arguments("https://example.com/?next=/")]
    [Arguments("https://example.com/#/")]
    [Arguments("https://example.com@evil.example/")]
    [Arguments("javascript:alert(1)/")]
    public async Task AddressTheMailsCouldNotUse_IsRefused_AndNamed(string? address)
    {
        var failure = await Assert.That(() => Read(address)).Throws<OptionsValidationException>();

        await Assert.That(failure!.Failures).Count().IsEqualTo(1);
        await Assert.That(failure.Message).Contains("Console:Address");
    }

    /// <summary>Two modules say it, as Identity and Businesses do.</summary>
    private static ConsoleOptions Read(string? address)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>(StringComparer.Ordinal) { ["Console:Address"] = address }
            )
            .Build();
        ServiceCollection services = new();
        new RegisteringModule("first", services, configuration).LinksToConsole();
        new RegisteringModule("second", services, configuration).LinksToConsole();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<ConsoleOptions>>().Value;
    }
}
