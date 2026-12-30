namespace Frappe.Platform.Analyzers;

/// <summary>Metadata names of the platform types the analyzers recognise. The analyzers reference no platform project.</summary>
internal static class KnownTypes
{
    public const string Command = "Frappe.Platform.Application.Abstractions.ICommand`1";
    public const string Query = "Frappe.Platform.Application.Abstractions.IQuery`1";
    public const string Policy = "Frappe.Platform.Application.Abstractions.Authorization.PolicyAttribute";
    public const string StepUp = "Frappe.Platform.Application.Abstractions.Authorization.StepUpAttribute";
    public const string Permission = "Frappe.Platform.Application.Abstractions.Authorization.PermissionAttribute";
    public const string SideEffect = "Frappe.Platform.Application.Abstractions.SideEffectAttribute";
    public const string ExternalEffect = "Frappe.Platform.Application.Abstractions.ExternalEffectAttribute";
    public const string System = "Frappe.Platform.Application.Abstractions.Authorization.SystemAttribute";
    public const string CommandHandler = "Frappe.Platform.Application.Abstractions.ICommandHandler`2";
    public const string QueryHandler = "Frappe.Platform.Application.Abstractions.IQueryHandler`2";
    public const string Publisher = "Frappe.Platform.Application.Abstractions.Messaging.IPublisher`2";
    public const string InternalMessage = "Frappe.Platform.Application.Abstractions.IInternalMessage";
    public const string IntegrationEvent = "Frappe.Platform.Contracts.IIntegrationEvent";
    public const string IntegrationCommandMessage = "Frappe.Platform.Contracts.IIntegrationCommand";
    public const string Endpoint = "Frappe.Platform.Http.IEndpoint";
    public const string ValueObject = "Frappe.Platform.Domain.IValueObject`1";
    public const string Entity = "Frappe.Platform.Domain.Entity`1";
    public const string Personal = "Frappe.Platform.Domain.PersonalAttribute";
    public const string PersonalData = "Frappe.Platform.Contracts.PersonalDataAttribute";
    public const string Audited = "Frappe.Platform.Application.Abstractions.Auditing.AuditedAttribute";
    public const string AuditNote = "Frappe.Platform.Application.Abstractions.Auditing.IAuditNote";
    public const string DbSet = "Microsoft.EntityFrameworkCore.DbSet`1";
    public const string Saga = "Frappe.Platform.Application.Abstractions.Sagas.Saga`1";
    public const string SagaContext = "Frappe.Platform.Application.Abstractions.Sagas.SagaContext";
    public const string StartedBy = "Frappe.Platform.Application.Abstractions.Sagas.IStartedBy`1";
    public const string Handles = "Frappe.Platform.Application.Abstractions.Sagas.IHandles`1";
    public const string HandlesTimeout = "Frappe.Platform.Application.Abstractions.Sagas.IHandlesTimeout`1";
    public const string Event = "Frappe.Platform.Contracts.EventAttribute";
    public const string IntegrationCommand = "Frappe.Platform.Contracts.CommandAttribute";
    public const string AlreadyHandled = "Frappe.Platform.Messaging.AlreadyHandledAttribute";
    public const string RetryOn = "Frappe.Platform.Messaging.RetryOnAttribute";
    public const string Metric = "Frappe.Platform.Domain.MetricAttribute";
    public const string Result = "Frappe.Platform.Primitives.Result";
    public const string ResultOfT = "Frappe.Platform.Primitives.Result`1";
    public const string Error = "Frappe.Platform.Primitives.Error";
    public const string Guid = "System.Guid";
    public const string Task = "System.Threading.Tasks.Task`1";
    public const string ValueTask = "System.Threading.Tasks.ValueTask`1";
}
