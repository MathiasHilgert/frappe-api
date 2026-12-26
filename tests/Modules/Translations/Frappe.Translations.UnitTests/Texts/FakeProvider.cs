using System.Collections.Concurrent;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;

namespace Frappe.Translations.UnitTests.Texts;

/// <summary>Translates by putting the language before the text, and keeps what it was asked.</summary>
internal sealed class FakeProvider : ITranslationProvider
{
    private readonly ConcurrentQueue<ProviderRequest> _asked = new();

    public string Name => "fake";

    public IReadOnlyList<Locale> Languages { get; } = [TextFixtures.German, TextFixtures.English, TextFixtures.Spanish];

    public IReadOnlyList<ProviderRequest> Asked => [.. _asked];

    /// <summary>Why it fails, by language.</summary>
    public Dictionary<Locale, FailureReason> Fails { get; } = [];

    /// <summary>A language it never answers in.</summary>
    public Locale? Hangs { get; set; }

    public Task<double?> UsedAsync(CancellationToken cancellationToken) => Task.FromResult<double?>(null);

    public async Task<ProviderAnswer> TranslateAsync(ProviderRequest request, CancellationToken cancellationToken)
    {
        _asked.Enqueue(request);
        if (request.To == Hangs)
            await new TaskCompletionSource().Task.WaitAsync(cancellationToken);

        return Fails.TryGetValue(request.To, out var reason)
            ? ProviderAnswer.Failed(reason)
            : ProviderAnswer.Of([.. request.Texts.Select(text => $"{request.To}:{text}")]);
    }
}
