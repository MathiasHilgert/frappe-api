using Frappe.Businesses.Domain.Creations;

namespace Frappe.Businesses.Application.Ports;

/// <summary>What somebody created before.</summary>
/// <param name="Made">The request that already created a business with this key, if there is one.</param>
/// <param name="PrimaryOf">Of how many businesses they are the primary owner. One that is being closed takes its place.</param>
internal sealed record CreationsSoFar(CreationRequest? Made, int PrimaryOf);
