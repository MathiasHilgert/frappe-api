using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The session the authentication step found for a request.</summary>
internal sealed record RequestSession(ICurrentPrincipal Principal);
