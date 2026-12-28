using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests.Deliveries;

/// <summary>What a provider tells a business: it signs in as nobody.</summary>
[Webhook]
internal sealed record AcceptDelivery(WidgetName Parcel) : ICommand<Result<Guid>>;
