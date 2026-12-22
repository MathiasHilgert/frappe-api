using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// What happens to an idempotency key when its request was rolled back: a 4xx says something about the request
/// and is kept for the retry; a 5xx says nothing about it and gives the key back.
/// </summary>
public sealed class IdempotencySettlementTests
{
    private static readonly IdempotencyRequest Request = new(
        new TenantId(Guid.CreateVersion7()),
        "user-1",
        "key-1",
        "hash",
        Guid.CreateVersion7()
    );

    [Test]
    [Arguments(StatusCodes.Status500InternalServerError)]
    [Arguments(StatusCodes.Status503ServiceUnavailable)]
    public async Task ServerError_IsNeverStored_AndReleasesTheKey(int status)
    {
        var store = new RecordingStore();

        await SettleAsync(store, status);

        await Assert.That(store.Released).IsEqualTo(1);
        await Assert.That(store.Stored).IsNull();
    }

    [Test]
    public async Task AnswerThatAsksForAProof_ReleasesTheKey_SoTheSameRequestGoesThroughAfterIt()
    {
        var store = new RecordingStore();

        await SettleAsync(store, StatusCodes.Status403Forbidden, TriggerStatus.ReauthenticationRequired);

        await Assert.That(store.Released).IsEqualTo(1);
        await Assert.That(store.Stored).IsNull();
    }

    [Test]
    public async Task AnswerThatSaysToWait_ReleasesTheKey_SoTheSameRequestGoesThroughAfterIt()
    {
        var store = new RecordingStore();
        var tooSoon = Error.TooSoon("hosts.sample.too_soon", "A moment ago.", TimeSpan.FromSeconds(30));

        await SettleAsync(store, TypedResults.Problem(tooSoon.ToProblem()));

        await Assert.That(store.Released).IsEqualTo(1);
        await Assert.That(store.Stored).IsNull();
    }

    [Test]
    [Arguments(StatusCodes.Status400BadRequest)]
    [Arguments(StatusCodes.Status404NotFound)]
    [Arguments(StatusCodes.Status409Conflict)]
    public async Task ClientError_IsStoredForTheRetry_AndKeepsTheKey(int status)
    {
        var store = new RecordingStore();

        await SettleAsync(store, status);

        await Assert.That(store.Released).IsEqualTo(0);
        await Assert.That(store.Stored!.StatusCode).IsEqualTo(status);
        await Assert.That(store.Stored.Headers["Content-Type"]).IsEqualTo("application/problem+json");
        await Assert.That(store.Stored.Body.Length).IsGreaterThan(0);
    }

    private static Task SettleAsync(RecordingStore store, int status, TriggerStatus run = TriggerStatus.Failed) =>
        SettleAsync(store, Problems.Of(status), run);

    private static async Task SettleAsync(
        RecordingStore store,
        IResult answer,
        TriggerStatus run = TriggerStatus.Failed
    )
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .AddSingleton<IIdempotencyStore>(store)
            .BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        TriggerOutcome<object?> outcome = new(run, Value: null, Error: null, Steps: []);

        await Idempotency.SettleAsync(http, Request, outcome, answer);
    }

    private sealed class RecordingStore : IIdempotencyStore
    {
        public int Released { get; private set; }

        public IdempotentResponse? Stored { get; private set; }

        public ValueTask<IdempotencyReservation> ReserveAsync(
            IdempotencyRequest request,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask<IdempotentResponse?> FindCompletedAsync(
            IdempotencyRequest request,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask<bool> CompleteAsync(
            IdempotencyRequest request,
            IdempotentResponse response,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask CompleteSeparatelyAsync(
            IdempotencyRequest request,
            IdempotentResponse response,
            CancellationToken cancellationToken
        )
        {
            Stored = response;
            return ValueTask.CompletedTask;
        }

        public ValueTask ReleaseAsync(IdempotencyRequest request, CancellationToken cancellationToken)
        {
            Released++;
            return ValueTask.CompletedTask;
        }
    }
}
