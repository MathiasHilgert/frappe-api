namespace Frappe.Platform.Persistence.Internal;

/// <summary>A module's DbContext, as its <c>IModule</c> registered it.</summary>
/// <param name="Module">The module's name, which is also its schema.</param>
/// <param name="Context">The DbContext type.</param>
/// <param name="LoadReferenceData">Runs every <see cref="IReferenceData{TContext}"/> of the module on a context.</param>
internal sealed record ModuleDbContextRegistration(
    string Module,
    Type Context,
    Func<IServiceProvider, ModuleDbContext, CancellationToken, Task> LoadReferenceData
);
