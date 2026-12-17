using Frappe.Platform.Scheduling;
using Frappe.Platform.Triggers;
using Quartz;
using IJob = Frappe.Platform.Scheduling.IJob;

namespace Frappe.ArchitectureTests;

public sealed class JobTests
{
    private const string Adapter = "Frappe.Platform.Scheduling.Quartz";

    [Test]
    public async Task EveryModuleJob_SaysWhenAndForWhomItRuns()
    {
        // Building the catalog validates the attributes; the clock parses the schedule only when a Jobs host starts.
        var catalog = new JobCatalog([
            .. PlatformAssemblies.ModulePresentation.SelectMany(assembly =>
                assembly.GetTypes().Select(type => ((string?)TriggerDescriptor.ModuleOf(assembly), type))
            ),
        ]);

        await Assert.That(catalog.Jobs.Any(job => job.IsPerTenant)).IsTrue();
        await Assert.That(catalog.Jobs.Any(job => !job.IsPerTenant)).IsTrue();
        await Assert
            .That(
                catalog.Jobs.Where(job => !CronExpression.TryParse(job.Cron, out _)).Select(job => job.Name).ToArray()
            )
            .IsEmpty();
    }

    [Test]
    public async Task Jobs_LiveInPresentation()
    {
        var misplaced = PlatformAssemblies
            .ModuleApplication.Concat(PlatformAssemblies.ModuleInfrastructure)
            .Concat(PlatformAssemblies.ModuleContracts)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => typeof(IJob).IsAssignableFrom(type));

        await Assert.That(misplaced.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task Quartz_IsReferencedOnlyByItsAdapter()
    {
        var users = Directory
            .EnumerateFiles(AppContext.BaseDirectory, "Frappe.*.dll")
            .Select(System.Reflection.Assembly.LoadFrom)
            .Where(assembly => assembly != typeof(JobTests).Assembly)
            .Where(assembly =>
                assembly
                    .GetReferencedAssemblies()
                    .Any(reference => reference.Name!.StartsWith("Quartz", StringComparison.Ordinal))
            )
            .Select(assembly => assembly.GetName().Name!)
            .ToArray();

        await Assert.That(users).IsEquivalentTo([Adapter]);
    }
}
