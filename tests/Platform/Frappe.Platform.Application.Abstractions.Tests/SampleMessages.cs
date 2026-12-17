using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Tests;

internal static class SampleMessages
{
    [Permission("platform.sample.rename"), StepUp, Slo(Availability = 99.9, LatencyP95Ms = 300)]
    internal sealed record RenameSample(LocalizedText Name) : ICommand<Result>;

    [System, Requires<IFormatProvider>]
    internal sealed record GetSampleSummary(Guid SampleId) : IQuery<Result<string>>;

    [Self(nameof(UserId))]
    internal sealed record GetMySamples(Guid UserId) : IQuery<Result<string>>;

    internal sealed class RenameSampleHandler : ICommandHandler<RenameSample, Result>
    {
        public ValueTask<Result> Handle(RenameSample command, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Success);
    }
}
