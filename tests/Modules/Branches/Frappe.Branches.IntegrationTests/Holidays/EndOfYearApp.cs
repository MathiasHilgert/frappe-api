using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// It is the 30th of December, whatever day the tests run: the holidays of the next year are all less than a year away, which
/// is as far as they are listed.
/// </summary>
public sealed class EndOfYearApp : HolidaysApp
{
    private static readonly TimeSpan Ahead = UntilTheEnd(TimeProvider.System.GetUtcNow());

    protected override TimeProvider Clock { get; } = new Shifted(Ahead);

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        services.AddSingleton(Clock);
    }

    private static TimeSpan UntilTheEnd(DateTimeOffset now) =>
        new DateTimeOffset(now.Year, 12, 30, 15, 0, 0, TimeSpan.Zero) - now;

    private sealed class Shifted(TimeSpan by) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + by;
    }
}
