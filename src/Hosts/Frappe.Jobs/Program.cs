using Frappe.Hosting.Defaults;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;

// The Clock role: the clock triggers of jobs. It maps no endpoint and consumes no message.
await HealthProbe.RunIfRequestedAsync(args);

var builder = WebApplication.CreateBuilder(args);
builder.AddFrappeDefaults(HostRole.Jobs);
builder.AddModules(FrappeModules.All);

var app = builder.Build();
await app.RunAsync();
