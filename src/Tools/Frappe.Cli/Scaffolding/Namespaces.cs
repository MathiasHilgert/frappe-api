namespace Frappe.Cli.Scaffolding;

/// <summary>The platform namespaces generated code uses.</summary>
internal static class Namespaces
{
    public const string Abstractions = "Frappe.Platform.Application.Abstractions";
    public const string Authorization = Abstractions + ".Authorization";
    public const string Messages = Abstractions + ".Messaging";
    public const string Paging = Abstractions + ".Paging";
    public const string Sagas = Abstractions + ".Sagas";
    public const string Tenancy = Abstractions + ".Tenancy";
    public const string Contracts = "Frappe.Platform.Contracts";
    public const string Domain = "Frappe.Platform.Domain";
    public const string Http = "Frappe.Platform.Http";
    public const string Messaging = "Frappe.Platform.Messaging";
    public const string Persistence = "Frappe.Platform.Persistence";
    public const string Primitives = "Frappe.Platform.Primitives";
    public const string Scheduling = "Frappe.Platform.Scheduling";
    public const string Testing = "Frappe.Platform.Testing";
    public const string EntityFramework = "Microsoft.EntityFrameworkCore";
    public const string Services = "Microsoft.Extensions.DependencyInjection";
    public const string FakeTime = "Microsoft.Extensions.Time.Testing";

    /// <summary>What every file with an endpoint uses.</summary>
    public static readonly IReadOnlyList<string> Endpoint =
    [
        Abstractions,
        Http,
        Primitives,
        "Microsoft.AspNetCore.Builder",
        "Microsoft.AspNetCore.Http.HttpResults",
        "Microsoft.AspNetCore.Routing",
    ];
}
