namespace Frappe.Architecture.Tests;

/// <summary>
/// Every module under <c>src/Modules</c>, and the well-formed sample module under <c>tests/Fixtures/Sample</c>, keeps the shape of a module
/// (S2, S8, S9), checked on its built assemblies.
/// </summary>
public sealed class ModuleShapeTests
{
    [Test]
    public async Task Every_module_directory_is_loaded_from_its_built_assemblies()
    {
        // Arrange
        var directories = Repository.ModuleDirectories();

        // Act
        var modules = ModuleLoader.FromRunningApplication(Repository.ProjectsUnder("src/Modules"));

        // Assert
        await Assert.That(modules.Select(module => module.Name)).IsEquivalentTo(directories);
    }

    [Test]
    [Arguments("MOD-01")]
    [Arguments("MOD-02")]
    [Arguments("MOD-03")]
    [Arguments("MOD-05")]
    public async Task Every_module_keeps_the_rule(string rule)
    {
        // Arrange
        var modules = ModuleLoader.FromRunningApplication(Repository.ProjectsUnder("src/Modules"));

        // Act
        var violations = ModuleRules.Check(rule, modules);

        // Assert
        await Assert.That(violations).IsEmpty();
    }

    [Test]
    [Arguments("MOD-01")]
    [Arguments("MOD-02")]
    [Arguments("MOD-03")]
    [Arguments("MOD-05")]
    public async Task The_sample_module_keeps_the_rule(string rule)
    {
        // Arrange
        var sample = ModuleLoader.FromRunningApplication(Repository.ProjectsUnder("tests/Fixtures/Sample"));

        // Act
        var violations = ModuleRules.Check(rule, sample);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sample.Single().Assemblies.Select(assembly => assembly.Name))
                .IsEquivalentTo([
                    "Frappe.Sample.Api", "Frappe.Sample.Application", "Frappe.Sample.Contracts", "Frappe.Sample.Domain",
                    "Frappe.Sample.Infrastructure",
                ]);
            await Assert.That(violations).IsEmpty();
        }
    }
}
