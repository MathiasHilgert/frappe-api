using TUnit.Assertions.Enums;

namespace Frappe.Platform.Analyzers.Tests;

public sealed class TrackingQueryAnalyzerTests
{
    [Test]
    [Arguments("context.Samples")]
    [Arguments("context.Samples.Where(text => text.Length > 1)")]
    [Arguments("context.Set<string>()")]
    public async Task QueryServiceThatTracks_ReportsIt(string read)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<TrackingQueryAnalyzer>(Reader("IGetSampleQueryService", read));

        await Assert.That(diagnostics).IsEquivalentTo(["FRAPPE1017"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("context.Samples.AsNoTracking()")]
    [Arguments("context.Set<string>().AsNoTracking().Where(text => text.Length > 1)")]
    public async Task QueryServiceThatDoesNotTrack_ReportsNothing(string read)
    {
        var diagnostics = await AnalyzerRunner.RunAsync<TrackingQueryAnalyzer>(Reader("IGetSampleQueryService", read));

        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task Repository_MayTrack()
    {
        var diagnostics = await AnalyzerRunner.RunAsync<TrackingQueryAnalyzer>(
            Reader("ISampleRepository", "context.Samples")
        );

        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>A stand-in for EF Core: the analyzer knows its types by name.</summary>
    private static string Reader(string port, string read) => $$"""
        namespace Microsoft.EntityFrameworkCore
        {
            public abstract class DbSet<T> : System.Linq.IQueryable<T>
            {
                public abstract Type ElementType { get; }

                public abstract System.Linq.Expressions.Expression Expression { get; }

                public abstract System.Linq.IQueryProvider Provider { get; }

                public abstract IEnumerator<T> GetEnumerator();

                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public static class Extensions
            {
                public static System.Linq.IQueryable<T> AsNoTracking<T>(this System.Linq.IQueryable<T> source) => source;
            }
        }

        namespace Frappe.Samples.Infrastructure
        {
            using System.Linq;
            using Microsoft.EntityFrameworkCore;

            internal abstract class SamplesContext
            {
                public abstract DbSet<string> Samples { get; }

                public abstract DbSet<T> Set<T>();
            }

            internal interface {{port}};

            internal sealed class Reader(SamplesContext context) : {{port}}
            {
                public IQueryable<string> Read() => {{read}};
            }
        }
        """;
}
