using Frappe.Api;

// The settings files sit next to the binary; the working directory may be anything.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
builder.AddFrappeApi();

var app = builder.Build();
app.MapFrappeApi();
await app.RunAsync();
